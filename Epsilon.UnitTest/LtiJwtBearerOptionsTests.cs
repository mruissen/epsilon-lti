using Epsilon.Host.WebApi.Lti;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Epsilon.UnitTest;

public sealed class LtiJwtBearerOptionsTests : IDisposable
{
    private readonly LtiKeyStore _keyStore = new LtiKeyStore(Mock.Of<IHttpClientFactory>(), TimeProvider.System, NullLogger<LtiKeyStore>.Instance);
    private readonly LtiTokenHandler _handler;

    public LtiJwtBearerOptionsTests()
    {
        _handler = new LtiTokenHandler([], _keyStore);
    }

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

    public void Dispose()
    {
        _keyStore.Dispose();
    }

    private void AssertConfigured(JwtBearerOptions options)
    {
        Assert.Same(_handler, Assert.Single(options.TokenHandlers));
        Assert.True(options.SaveToken);
        Assert.True(options.IncludeErrorDetails);
    }
}
