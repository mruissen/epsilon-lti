using System.Net.Http.Headers;
using Epsilon.Host.WebApi.Controllers;
using Epsilon.Host.WebApi.Data;
using Epsilon.Host.WebApi.TokenCheck;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Epsilon.UnitTest.Api.Support;

/// <summary>
/// Runs the real API in memory with its production pipeline. Only the edges are replaced:
/// outgoing HTTP goes to <see cref="FakeCanvas"/> and the database is an in-memory SQLite database.
/// </summary>
public sealed class EpsilonApi : WebApplicationFactory<LearningController>
{
    public const string FrontendOrigin = "https://epsilon.test";
    public const string CanvasAccessToken = "canvas-test-token";

    private readonly SqliteConnection _connection = new SqliteConnection("DataSource=:memory:");

    public EpsilonApi()
    {
        Canvas = new FakeCanvas(Platform);

        // The in-memory database exists for as long as this connection is open.
        _connection.Open();
        using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        context.Database.EnsureCreated();
        TestData.Seed(context);
    }

    public string Environment { get; init; } = "Production";

    /// <summary>When set, the user in the settings that replaces the one from the LTI token.</summary>
    public TestUser? OverrideUser { get; init; }

    public LtiPlatform Platform { get; } = new LtiPlatform();

    public FakeCanvas Canvas { get; }

    public HttpClient CreateAnonymousClient()
    {
        return CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, });
    }

    public HttpClient CreateClientWithToken(string token)
    {
        var client = CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client;
    }

    public HttpClient CreateClientFor(TestUser user)
    {
        return CreateClientWithToken(Platform.IssueToken(user.Id, user == TestData.Teacher));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environment);
        builder.UseSetting("Lti:TargetUri", FrontendOrigin);
        builder.UseSetting("Lti:Platforms:0:Id", LtiPlatform.Id);
        builder.UseSetting("Lti:Platforms:0:Name", "Test");
        builder.UseSetting("Lti:Platforms:0:Issuer", LtiPlatform.Issuer);
        builder.UseSetting("Lti:Platforms:0:ClientId", LtiPlatform.ClientId);
        builder.UseSetting("Lti:Platforms:0:JwkSetUrl", LtiPlatform.JwkSetUrl);
        builder.UseSetting("Canvas:ApiUrl", "https://canvas.test/api/");
        builder.UseSetting("Canvas:AccessToken", CanvasAccessToken);

        // Always set these, because the settings of a developer may also override the current user.
        builder.UseSetting("Canvas:OverrideCourseId", OverrideUser == null ? string.Empty : $"{TestData.CourseId}");
        builder.UseSetting("Canvas:OverrideUserId", $"{OverrideUser?.Id}");

        builder.ConfigureLogging(static logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.AddTransient<IStartupFilter, ServerErrorStartupFilter>();
            services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => Canvas));

            // The daily check of the token calls Canvas at startup, which would mix with the calls of a test.
            services.Remove(services.Single(static s => s.ImplementationType == typeof(TokenCheckService)));

            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            Canvas.Dispose();
            _connection.Dispose();
            Platform.Dispose();
        }
    }

    /// <summary>
    /// The in-memory server rethrows unhandled exceptions in the test. Answer with a 500 instead, like the real server does.
    /// </summary>
    private sealed class ServerErrorStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                app.Use(static async (HttpContext context, RequestDelegate nextMiddleware) =>
                {
                    try
                    {
                        await nextMiddleware(context);
                    }
                    catch (Exception exception) when (!context.Response.HasStarted)
                    {
                        context.Response.Clear();
                        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                        await context.Response.WriteAsync(exception.ToString());
                    }
                });
                next(app);
            };
        }
    }
}
