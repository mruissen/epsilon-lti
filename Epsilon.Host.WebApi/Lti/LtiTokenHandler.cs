using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Epsilon.Host.WebApi.Lti;

/// <summary>
/// Validates a launch token with the settings and keys of the platform that it names.
/// </summary>
public class LtiTokenHandler : TokenHandler
{
    private readonly IReadOnlyCollection<ToolPlatform> _platforms;
    private readonly LtiKeyStore _keyStore;
    private readonly JsonWebTokenHandler _tokenHandler = new JsonWebTokenHandler();

    public LtiTokenHandler(IEnumerable<ToolPlatform> platforms, LtiKeyStore keyStore)
    {
        _platforms = platforms.ToList();
        _keyStore = keyStore;
    }

    public override async Task<TokenValidationResult> ValidateTokenAsync(string token, TokenValidationParameters validationParameters)
    {
        ArgumentNullException.ThrowIfNull(validationParameters);

        if (!_tokenHandler.CanReadToken(token))
        {
            return Invalid("The token is malformed");
        }

        var message = new LtiMessage(token);
        var platform = _platforms.FirstOrDefault(p => p.Id == message.PlatformId);
        if (message.PlatformId == null || platform == null)
        {
            return Invalid("The platform is unknown");
        }

        var parameters = validationParameters.Clone();
        parameters.ValidIssuer = platform.Issuer;
        parameters.ValidAudience = platform.ClientId;
        parameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256,];
        parameters.IssuerSigningKeys = await _keyStore.GetKeys(platform, message.KeyId);

        return await _tokenHandler.ValidateTokenAsync(token, parameters);
    }

    private static TokenValidationResult Invalid(string reason)
    {
        return new TokenValidationResult { IsValid = false, Exception = new SecurityTokenException(reason), };
    }
}
