using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Tpcly.Lti;

namespace Epsilon.Host.WebApi;

public class LtiJwtBearerOptions : IConfigureNamedOptions<JwtBearerOptions>
{
    private readonly LtiSecurityTokenValidator _ltiTokenValidator;

    public LtiJwtBearerOptions(LtiSecurityTokenValidator ltiTokenValidator)
    {
        _ltiTokenValidator = ltiTokenValidator;
    }

    public void Configure(JwtBearerOptions options)
    {
        // Tpcly.Lti only offers a validator of the old type, which has to be switched on since ASP.NET Core 8.
        options.UseSecurityTokenValidators = true;
#pragma warning disable CS0618
        options.SecurityTokenValidators.Clear();
        options.SecurityTokenValidators.Add(_ltiTokenValidator);
#pragma warning restore CS0618

        options.IncludeErrorDetails = true;
        options.SaveToken = true;
    }

    public void Configure(string? name, JwtBearerOptions options)
    {
        Configure(options);
    }
}