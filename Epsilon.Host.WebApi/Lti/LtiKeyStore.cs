using Microsoft.IdentityModel.Tokens;

namespace Epsilon.Host.WebApi.Lti;

/// <summary>
/// Gets the public keys that a platform signs its launches with.
/// </summary>
public class LtiKeyStore
{
    private readonly IHttpClientFactory _clientFactory;

    public LtiKeyStore(IHttpClientFactory clientFactory)
    {
        _clientFactory = clientFactory;
    }

    public async Task<IList<SecurityKey>> GetKeys(ToolPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(platform);

        using var client = _clientFactory.CreateClient(nameof(LtiKeyStore));

        return new JsonWebKeySet(await client.GetStringAsync(platform.JwkSetUrl)).GetSigningKeys();
    }
}
