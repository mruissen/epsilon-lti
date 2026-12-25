using System.Collections.Concurrent;
using Microsoft.IdentityModel.Tokens;

namespace Epsilon.Host.WebApi.Lti;

/// <summary>
/// Remembers the public keys that a platform signs its launches with, so that not every request has to fetch them.
/// </summary>
public sealed partial class LtiKeyStore : IDisposable
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    /// <summary>Time between two fetches, so that tokens with made-up keys can't cause a fetch each.</summary>
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<Uri, CachedKeys> _cache = new ConcurrentDictionary<Uri, CachedKeys>();
    private readonly SemaphoreSlim _fetchLock = new SemaphoreSlim(1);
    private readonly IHttpClientFactory _clientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<LtiKeyStore> _logger;

    public LtiKeyStore(IHttpClientFactory clientFactory, TimeProvider timeProvider, ILogger<LtiKeyStore> logger)
    {
        _clientFactory = clientFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <param name="platform">Platform that signed the token.</param>
    /// <param name="keyId">Key the token names. A platform replaces its keys now and then, so an unknown one is a reason to fetch them again.</param>
    public async Task<IList<SecurityKey>> GetKeys(ToolPlatform platform, string? keyId)
    {
        ArgumentNullException.ThrowIfNull(platform);

        if (TryGetCached(platform.JwkSetUrl, keyId, out var keys))
        {
            return keys;
        }

        await _fetchLock.WaitAsync();
        try
        {
            // Another request may have fetched them in the meantime.
            if (!TryGetCached(platform.JwkSetUrl, keyId, out keys))
            {
                keys = await Fetch(platform.JwkSetUrl, keys);
            }

            return keys;
        }
        finally
        {
            _fetchLock.Release();
        }
    }

    public void Dispose()
    {
        _fetchLock.Dispose();
    }

    private bool TryGetCached(Uri address, string? keyId, out IList<SecurityKey> keys)
    {
        if (!_cache.TryGetValue(address, out var cached))
        {
            keys = [];
            return false;
        }

        keys = cached.Keys;
        var now = _timeProvider.GetUtcNow();
        var isUsable = now - cached.FetchedAt < Lifetime && cached.Keys.Any(k => k.KeyId == keyId);

        return isUsable || now - cached.AttemptedAt < MinimumInterval;
    }

    private async Task<IList<SecurityKey>> Fetch(Uri address, IList<SecurityKey> previousKeys)
    {
        var now = _timeProvider.GetUtcNow();
        try
        {
            using var client = _clientFactory.CreateClient(nameof(LtiKeyStore));
            var keys = new JsonWebKeySet(await client.GetStringAsync(address)).GetSigningKeys();
            _cache[address] = new CachedKeys(keys, now, now);

            return keys;
        }
        catch (Exception exception) when (previousKeys.Count > 0 && exception is (HttpRequestException or TaskCanceledException or ArgumentException))
        {
            // Users can keep working during a short outage of the platform.
            LogNotRefreshed(exception, address.Host);
            _cache[address] = _cache[address] with { AttemptedAt = now, };

            return previousKeys;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not refresh the LTI keys of {Host}, so the previous ones are used")]
    private partial void LogNotRefreshed(Exception exception, string host);

    private sealed record CachedKeys(IList<SecurityKey> Keys, DateTimeOffset FetchedAt, DateTimeOffset AttemptedAt);
}
