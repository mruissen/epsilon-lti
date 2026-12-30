using Epsilon.Abstractions;
using Epsilon.Host.WebApi;
using Epsilon.Host.WebApi.Options;
using Epsilon.UnitTest.Api.Support;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Epsilon.UnitTest;

public sealed class CanvasUserSessionAccessorTests : IDisposable
{
    private readonly LtiPlatform _platform = new LtiPlatform();

    [Fact]
    public async Task GetSession_OutsideOfRequest_ReturnsNull()
    {
        var accessor = new CanvasUserSessionAccessor(new HttpContextAccessor(), Microsoft.Extensions.Options.Options.Create(new CanvasOptions()), CreateEnvironment(Environments.Production));

        Assert.Null(await accessor.GetSessionAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetSession_ReadsTheUserFromTheToken(bool isTeacher)
    {
        var session = await GetSession(_platform.IssueToken(101, isTeacher), new CanvasOptions());

        Assert.Equal(new CanvasUserSession(TestData.CourseId, 101, isTeacher), session);
    }

    [Fact]
    public async Task GetSession_WithoutToken_ReturnsNull()
    {
        Assert.Null(await GetSession(null, new CanvasOptions()));
    }

    [Fact]
    public async Task GetSession_WithoutCustomClaims_ReturnsNull()
    {
        Assert.Null(await GetSession(_platform.IssueToken(101, withCustomClaims: false), new CanvasOptions()));
    }

    [Fact]
    public async Task GetSession_WithOverrideInProduction_ReturnsTheUserFromTheToken()
    {
        var session = await GetSession(_platform.IssueToken(101), new CanvasOptions { OverrideCourseId = 1, OverrideUserId = 2, });

        Assert.Equal(new CanvasUserSession(TestData.CourseId, 101, false), session);
    }

    [Fact]
    public async Task GetSession_WithOverrideInDevelopment_ReturnsTheUserFromTheSettingsAsTeacher()
    {
        var session = await GetSession(null, new CanvasOptions { OverrideCourseId = 1, OverrideUserId = 2, }, Environments.Development);

        Assert.Equal(new CanvasUserSession(1, 2, true), session);
    }

    public void Dispose()
    {
        _platform.Dispose();
    }

    private static IHostEnvironment CreateEnvironment(string name)
    {
        return Mock.Of<IHostEnvironment>(e => e.EnvironmentName == name);
    }

    private static async Task<CanvasUserSession?> GetSession(string? token, CanvasOptions options, string environment = "Production")
    {
        var properties = new AuthenticationProperties();
        if (token != null)
        {
            properties.StoreTokens(new[] { new AuthenticationToken { Name = "access_token", Value = token, }, });
        }

        var ticket = new AuthenticationTicket(new System.Security.Claims.ClaimsPrincipal(), properties, "Test");
        var authentication = new Mock<IAuthenticationService>();
        authentication.Setup(static a => a.AuthenticateAsync(It.IsAny<HttpContext>(), null)).ReturnsAsync(AuthenticateResult.Success(ticket));
        using var services = new ServiceCollection().AddSingleton(authentication.Object).BuildServiceProvider();
        var context = new HttpContextAccessor { HttpContext = new DefaultHttpContext { RequestServices = services, }, };

        return await new CanvasUserSessionAccessor(context, Microsoft.Extensions.Options.Options.Create(options), CreateEnvironment(environment)).GetSessionAsync();
    }
}
