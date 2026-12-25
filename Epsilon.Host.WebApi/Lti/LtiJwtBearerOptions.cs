using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace Epsilon.Host.WebApi.Lti;

public class LtiJwtBearerOptions : IConfigureNamedOptions<JwtBearerOptions>
{
    private readonly LtiTokenHandler _tokenHandler;

    public LtiJwtBearerOptions(LtiTokenHandler tokenHandler)
    {
        _tokenHandler = tokenHandler;
    }

    public void Configure(JwtBearerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.TokenHandlers.Clear();
        options.TokenHandlers.Add(_tokenHandler);

        options.IncludeErrorDetails = true;
        options.SaveToken = true;
    }

    public void Configure(string? name, JwtBearerOptions options)
    {
        Configure(options);
    }
}
