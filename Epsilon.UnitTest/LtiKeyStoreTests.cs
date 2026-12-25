using System.Net;
using Epsilon.Host.WebApi.Lti;
using Epsilon.UnitTest.Api.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Epsilon.UnitTest;

public sealed class LtiKeyStoreTests : IDisposable
{
    private static readonly ToolPlatform s_platform = new ToolPlatform
    {
        Id = LtiPlatform.Id,
        Issuer = LtiPlatform.Issuer,
        ClientId = LtiPlatform.ClientId,
        JwkSetUrl = new Uri(LtiPlatform.JwkSetUrl),
    };

    private readonly LtiPlatform _platform = new LtiPlatform();
    private readonly KeyServer _server;
    private readonly Mock<TimeProvider> _time = new Mock<TimeProvider> { CallBase = true, };
    private readonly LtiKeyStore _store;
    private DateTimeOffset _now = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public LtiKeyStoreTests()
    {
        _server = new KeyServer(_platform.GetJwks());
        _time.Setup(static t => t.GetUtcNow()).Returns(() => _now);
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(static f => f.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(_server, false));
        _store = new LtiKeyStore(factory.Object, _time.Object, NullLogger<LtiKeyStore>.Instance);
    }

    [Fact]
    public async Task KnownKey_IsFetchedAgainAfterTheLifetime()
    {
        await _store.GetKeys(s_platform, LtiPlatform.KeyId);
        _now += LtiKeyStore.Lifetime - TimeSpan.FromSeconds(1);
        await _store.GetKeys(s_platform, LtiPlatform.KeyId);
        Assert.Equal(1, _server.Fetches);

        _now += TimeSpan.FromSeconds(1);
        await _store.GetKeys(s_platform, LtiPlatform.KeyId);
        Assert.Equal(2, _server.Fetches);
    }

    [Fact]
    public async Task UnknownKey_IsFetchedAtMostOncePerInterval()
    {
        await _store.GetKeys(s_platform, "new-key");
        await _store.GetKeys(s_platform, "new-key");
        Assert.Equal(1, _server.Fetches);

        _now += LtiKeyStore.MinimumInterval;
        await _store.GetKeys(s_platform, "new-key");
        await _store.GetKeys(s_platform, "new-key");
        Assert.Equal(2, _server.Fetches);
    }

    [Fact]
    public async Task ParallelRequests_FetchOnce()
    {
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => _store.GetKeys(s_platform, LtiPlatform.KeyId)));

        Assert.Equal(1, _server.Fetches);
    }

    [Fact]
    public async Task WhenThePlatformFails_ThePreviousKeysAreUsed()
    {
        var keys = await _store.GetKeys(s_platform, LtiPlatform.KeyId);
        _server.Status = HttpStatusCode.BadGateway;
        _now += LtiKeyStore.Lifetime;

        Assert.Same(keys, await _store.GetKeys(s_platform, LtiPlatform.KeyId));
        await _store.GetKeys(s_platform, LtiPlatform.KeyId);

        Assert.Equal(2, _server.Fetches);
    }

    [Fact]
    public async Task WhenThePlatformFailsTheFirstTime_TheNextRequestTriesAgain()
    {
        _server.Status = HttpStatusCode.BadGateway;
        await Assert.ThrowsAsync<HttpRequestException>(() => _store.GetKeys(s_platform, LtiPlatform.KeyId));
        _server.Status = HttpStatusCode.OK;

        Assert.Single(await _store.GetKeys(s_platform, LtiPlatform.KeyId));
    }

    public void Dispose()
    {
        _store.Dispose();
        _server.Dispose();
        _platform.Dispose();
    }

    private sealed class KeyServer : HttpMessageHandler
    {
        private readonly string _keys;
        private int _fetches;

        public KeyServer(string keys)
        {
            _keys = keys;
        }

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public int Fetches => _fetches;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _fetches);
            await Task.Yield();

            return new HttpResponseMessage(Status) { Content = new StringContent(_keys), };
        }
    }
}
