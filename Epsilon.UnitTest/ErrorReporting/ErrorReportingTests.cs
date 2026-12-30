using System.Net;
using System.Text.Json;
using Epsilon.Host.WebApi.ErrorReporting;
using Microsoft.Extensions.Logging;

namespace Epsilon.UnitTest.ErrorReporting;

public class ErrorReportingTests
{
    [Fact]
    public async Task Error_IsSentWithTheFieldsOfTheWebhook()
    {
        using var api = new ReportingApi();

        api.Logger.LogError(new EventId(7, "Broken"), new InvalidOperationException("Details"), "Failed for {Id}", 5);
        await api.Servers.WaitForReports(1);

        var request = Assert.Single(api.Servers.Reports);
        Assert.Null(request.Authorization);

        using var document = JsonDocument.Parse(request.Body);
        var report = document.RootElement.EnumerateObject().ToDictionary(static p => p.Name, static p => p.Value.GetString());
        Assert.Equal(new[] { "Message", "TimeUtc", "Level", "Category", "EventId", "EventName", "Exception", "ServerDomain", }, report.Keys);
        Assert.Equal("Failed for 5", report["Message"]);
        Assert.Equal("Error", report["Level"]);
        Assert.Equal("Test", report["Category"]);
        Assert.Equal("7", report["EventId"]);
        Assert.Equal("Broken", report["EventName"]);
        Assert.Equal("System.InvalidOperationException: Details", report["Exception"]);
        Assert.Equal("epsilon.test", report["ServerDomain"]);

        // The format the webhook accepts.
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d{1,7})?\+00:00$", report["TimeUtc"]);
    }

    [Fact]
    public async Task OnlyErrorsAndCriticalErrors_AreSent()
    {
        using var api = new ReportingApi();

        api.Logger.LogInformation("Information");
        api.Logger.LogWarning("Warning");
        api.Logger.LogError("Error");
        api.Logger.LogCritical("Critical");
        await api.Servers.WaitForReports(2);

        Assert.Collection(
            api.Servers.Reports,
            static r => Assert.Contains("\"Message\":\"Error\"", r.Body, StringComparison.Ordinal),
            static r => Assert.Contains("\"Message\":\"Critical\"", r.Body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task FailedReport_IsTriedThreeTimesBeforeTheNextOne()
    {
        using var api = new ReportingApi();
        for (var i = 0; i < ErrorReportService.MaxAttempts; i++)
        {
            api.Servers.WebhookStatuses.Enqueue(HttpStatusCode.InternalServerError);
        }

        api.Logger.LogError("First");
        api.Logger.LogError("Second");
        await api.Servers.WaitForReports(4);

        Assert.Equal(new[] { true, true, true, false, }, api.Servers.Reports.Select(static r => r.Body.Contains("First", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task WithoutWebhook_NothingIsSentAndTheApiWorks()
    {
        using var api = new ReportingApi(webhookUrl: string.Empty);
        using var client = api.CreateClient();

        api.Logger.LogError("Error");
        using var response = await client.GetAsync(new Uri("/api/learning/domain/outcomes", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(api.Logger.IsEnabled(LogLevel.Error));
        Assert.Empty(api.Servers.Reports);
    }

    [Fact]
    public async Task FullQueue_KeepsTheFirstReports()
    {
        var queue = new ErrorReportQueue();
        for (var i = 0; i <= ErrorReportQueue.Capacity; i++)
        {
            queue.Add(new ErrorReport($"{i}", DateTimeOffset.UnixEpoch, "Error", "Test", "0", string.Empty, string.Empty, string.Empty));
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var messages = new List<string>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var report in queue.ReadAll(timeout.Token))
            {
                messages.Add(report.Message);
            }
        });

        Assert.Equal(Enumerable.Range(0, ErrorReportQueue.Capacity).Select(static i => $"{i}"), messages);
    }
}
