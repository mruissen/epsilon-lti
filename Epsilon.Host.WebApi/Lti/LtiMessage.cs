using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Epsilon.Host.WebApi.Lti;

/// <summary>
/// The LTI claims of a launch token. Reading them does not validate the token, that is up to <see cref="LtiTokenHandler"/>.
/// </summary>
public class LtiMessage
{
    private const string ClaimPrefix = "https://purl.imsglobal.org/spec/lti/claim/";

    private readonly JsonWebToken _token;

    public LtiMessage(string token)
    {
        _token = new JsonWebToken(token);
    }

    public string KeyId => _token.Kid;

    public string? PlatformId => GetProperty("tool_platform", "guid");

    public IEnumerable<string> Roles => _token.Claims.Where(static c => c.Type == ClaimPrefix + "roles").Select(static c => c.Value);

    public string? GetCustom(string name)
    {
        return GetProperty("custom", name);
    }

    private string? GetProperty(string claim, string name)
    {
        return _token.TryGetPayloadValue<JsonElement>(ClaimPrefix + claim, out var value)
               && value.ValueKind == JsonValueKind.Object
               && value.TryGetProperty(name, out var property)
            ? property.ToString()
            : null;
    }
}
