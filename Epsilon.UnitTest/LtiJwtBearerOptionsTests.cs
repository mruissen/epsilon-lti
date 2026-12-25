using Epsilon.Host.WebApi.Lti;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Moq;

namespace Epsilon.UnitTest;

public class LtiJwtBearerOptionsTests
{
    private readonly LtiTokenHandler _handler = new LtiTokenHandler([], new LtiKeyStore(Mock.Of<IHttpClientFactory>()));

    [Fact]
    public void Configure_UsesOnlyTheLtiHandlerAndSavesTheToken()
    {
        var options = new JwtBearerOptions { SaveToken = false, };

        new LtiJwtBearerOptions(_handler).Configure(options);

        AssertConfigured(options);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(JwtBearerDefaults.AuthenticationScheme)]
    public void Configure_WithName_ConfiguresEveryScheme(string? name)
    {
        var options = new JwtBearerOptions { SaveToken = false, };

        new LtiJwtBearerOptions(_handler).Configure(name, options);

        AssertConfigured(options);
    }

    private void AssertConfigured(JwtBearerOptions options)
    {
        Assert.Same(_handler, Assert.Single(options.TokenHandlers));
        Assert.True(options.SaveToken);
        Assert.True(options.IncludeErrorDetails);
    }
}
