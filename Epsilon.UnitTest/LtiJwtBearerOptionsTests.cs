using Epsilon.Host.WebApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Moq;
using Tpcly.Lti;

namespace Epsilon.UnitTest;

public class LtiJwtBearerOptionsTests
{
    private readonly LtiSecurityTokenValidator _validator = new LtiSecurityTokenValidator(Mock.Of<IToolPlatformService>());

    [Fact]
    public void Configure_UsesOnlyTheLtiValidatorAndSavesTheToken()
    {
        var options = new JwtBearerOptions { SaveToken = false, };

        new LtiJwtBearerOptions(_validator).Configure(options);

        AssertConfigured(options);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(JwtBearerDefaults.AuthenticationScheme)]
    public void Configure_WithName_ConfiguresEveryScheme(string? name)
    {
        var options = new JwtBearerOptions { SaveToken = false, };

        new LtiJwtBearerOptions(_validator).Configure(name, options);

        AssertConfigured(options);
    }

    private void AssertConfigured(JwtBearerOptions options)
    {
        Assert.True(options.UseSecurityTokenValidators);
#pragma warning disable CS0618
        Assert.Same(_validator, Assert.Single(options.SecurityTokenValidators));
#pragma warning restore CS0618
        Assert.True(options.SaveToken);
        Assert.True(options.IncludeErrorDetails);
    }
}
