using System.Net;
using System.Text;
using System.Text.Json;
using Epsilon.UnitTest.Api.Support;
using Epsilon.UnitTest.ErrorReporting;

namespace Epsilon.UnitTest.TokenCheck;

public sealed class TokenCheckServiceTests : IDisposable
{
    private readonly ReportingApi _api = new ReportingApi(checkToken: true);

    [Fact]
    public async Task ActiveToken_IsCheckedEveryDayWithoutAnError()
    {
        _api.Servers.Canvas = static _ => ReportingApi.Json(HttpStatusCode.OK, "{\"id\":1}");

        var delays = await RunChecks(3);

        Assert.All(delays, static d => Assert.Equal(TimeSpan.FromDays(1), d));
        Assert.Equal(3, _api.Servers.CanvasRequests.Length);
        Assert.All(_api.Servers.CanvasRequests, static r => Assert.Equal((ReportingApi.CanvasUrl, $"Bearer {EpsilonApi.CanvasAccessToken}"), (r.Url, r.Authorization)));
        Assert.Empty(_api.Servers.Reports);
    }

    [Fact]
    public async Task InactiveToken_IsReportedAsAnErrorEveryDay()
    {
        _api.Servers.Canvas = static _ => ReportingApi.RejectedByCanvas();

        var delays = await RunChecks(2);
        await _api.Servers.WaitForReports(2);

        Assert.All(delays, static d => Assert.Equal(TimeSpan.FromDays(1), d));
        Assert.All(_api.Servers.Reports, static request =>
        {
            Assert.DoesNotContain(EpsilonApi.CanvasAccessToken, request.Body, StringComparison.Ordinal);

            using var report = JsonDocument.Parse(request.Body);
            Assert.Equal("The Canvas token of Epsilon is no longer active", report.RootElement.GetProperty("Message").GetString());
            Assert.Equal("CanvasTokenInactive", report.RootElement.GetProperty("EventName").GetString());
            Assert.StartsWith(
                "Epsilon.Host.WebApi.TokenCheck.CanvasTokenInactiveException: canvas.test rejected the token",
                report.RootElement.GetProperty("Exception").GetString(),
                StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("Outage")]
    [InlineData("Wrong address")]
    [InlineData("Maintenance page")]
    [InlineData("Rejected by a proxy")]
    [InlineData("No connection")]
    [InlineData("Timeout")]
    [InlineData("Rejected after a redirect, which drops the token")]
    public async Task UnclearAnswer_IsNotAnErrorButCheckedAgainAfterAnHour(string reason)
    {
        _api.Servers.Canvas = request => UnclearAnswer(reason, request);

        var delays = await RunChecks(2);

        Assert.All(delays, static d => Assert.Equal(TimeSpan.FromHours(1), d));
        Assert.Empty(_api.Servers.Reports);
    }

    public void Dispose()
    {
        _api.Dispose();
    }

    /// <summary>Starts the API and waits until it has checked the token a number of times.</summary>
    /// <returns>The time the service waited after each check.</returns>
    private async Task<TimeSpan[]> RunChecks(int count)
    {
        _api.Time.CheckLimit = count;
        _api.Start();

        return await _api.Time.CheckDelays.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }

    private static HttpResponseMessage UnclearAnswer(string reason, HttpRequestMessage request)
    {
        switch (reason)
        {
            case "Outage":
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            case "Wrong address":
                return ReportingApi.Json(HttpStatusCode.NotFound, "{\"message\":\"domain not found\"}");
            case "Maintenance page":
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html/>", Encoding.UTF8, "text/html"), };
            case "Rejected by a proxy":
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            case "No connection":
                throw new HttpRequestException(reason);
            case "Timeout":
                throw new TaskCanceledException(reason);
            default:
                request.RequestUri = new Uri("https://other.test/api/v1/users/self");
                return ReportingApi.RejectedByCanvas();
        }
    }
}
