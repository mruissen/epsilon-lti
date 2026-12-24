using System.Net;
using System.Text;
using Epsilon.Host.WebApi.Controllers;
using Epsilon.Host.WebApi.ErrorReporting;
using Epsilon.Host.WebApi.TokenCheck;
using Epsilon.UnitTest.Api.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Epsilon.UnitTest.ErrorReporting;

/// <summary>
/// Runs the real API with error reporting and the token check. Only Canvas, the webhook and the clock are replaced.
/// </summary>
public sealed class ReportingApi : IDisposable
{
    public const string CanvasUrl = "https://canvas.test/api/v1/users/self";
    public const string WebhookUrl = "https://n8n.test/webhook/secret";

    private readonly EpsilonApi _api = new EpsilonApi();
    private readonly WebApplicationFactory<LearningController> _factory;

    public ReportingApi(bool checkToken = false, string webhookUrl = WebhookUrl)
    {
        _factory = _api.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ErrorReporting:WebhookUrl", webhookUrl);
            builder.ConfigureTestServices(services =>
            {
                // The shared test API leaves these out.
                services.TryAddEnumerable(ServiceDescriptor.Singleton<ILoggerProvider, ErrorReportLoggerProvider>());
                if (checkToken)
                {
                    services.AddHostedService<TokenCheckService>();
                }

                services.AddSingleton<TimeProvider>(Time);
                services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => Servers));
            });
        });
    }

    public FakeServers Servers { get; } = new FakeServers();

    public SkippingTimeProvider Time { get; } = new SkippingTimeProvider();

    public ILogger Logger => _factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Test");

    public void Start()
    {
        _ = _factory.Server;
    }

    public HttpClient CreateClient()
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _api.Dispose();
        Servers.Dispose();
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string content)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(content, Encoding.UTF8, "application/json"), };
    }

    /// <summary>The answer of a real Canvas to a token that is expired, deleted or wrong.</summary>
    public static HttpResponseMessage RejectedByCanvas()
    {
        var response = Json(HttpStatusCode.Unauthorized, "{\"errors\":[{\"message\":\"Invalid access token.\"}]}");
        response.Headers.TryAddWithoutValidation("WWW-Authenticate", "Bearer realm=\"canvas-lms\"");

        return response;
    }
}

public sealed record SentRequest(string Url, string? Authorization, string Body);

public sealed class FakeServers : HttpMessageHandler
{
    private readonly object _lock = new object();
    private readonly List<SentRequest> _requests = new List<SentRequest>();
    private readonly SemaphoreSlim _reported = new SemaphoreSlim(0);

    public Func<HttpRequestMessage, HttpResponseMessage> Canvas { get; set; } = static _ => throw new InvalidOperationException("Unexpected call");

    /// <summary>Statuses of the first answers of the webhook. After those it accepts everything.</summary>
    public Queue<HttpStatusCode> WebhookStatuses { get; } = new Queue<HttpStatusCode>();

    public SentRequest[] CanvasRequests => Requests(static url => url != ReportingApi.WebhookUrl);

    public SentRequest[] Reports => Requests(static url => url == ReportingApi.WebhookUrl);

    /// <summary>Waits until this many more reports have reached the webhook.</summary>
    public async Task WaitForReports(int count)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.True(await _reported.WaitAsync(TimeSpan.FromSeconds(20)), $"Only {i} of {count} reports were sent");
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.AbsoluteUri;
        var body = request.Content == null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (_lock)
        {
            _requests.Add(new SentRequest(url, request.Headers.Authorization?.ToString(), body));
        }

        if (url != ReportingApi.WebhookUrl)
        {
            return Canvas(request);
        }

        _reported.Release();
        return new HttpResponseMessage(WebhookStatuses.TryDequeue(out var status) ? status : HttpStatusCode.OK);
    }

    protected override void Dispose(bool disposing)
    {
        _reported.Dispose();
        base.Dispose(disposing);
    }

    private SentRequest[] Requests(Func<string, bool> matches)
    {
        lock (_lock)
        {
            return _requests.Where(r => matches(r.Url)).ToArray();
        }
    }
}

/// <summary>Skips the long delays and remembers those between token checks. Stands still once the limit of those is reached.</summary>
public sealed class SkippingTimeProvider : TimeProvider
{
    private readonly List<TimeSpan> _checkDelays = new List<TimeSpan>();

    public int CheckLimit { get; set; } = 1;

    public TaskCompletionSource<TimeSpan[]> CheckDelays { get; } = new TaskCompletionSource<TimeSpan[]>(TaskCreationOptions.RunContinuationsAsynchronously);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime == ErrorReportService.RetryDelay)
        {
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }

        // Other parts of the API may use the clock too, but never for this long.
        if (dueTime < TokenCheckService.RetryInterval)
        {
            return base.CreateTimer(callback, state, dueTime, period);
        }

        _checkDelays.Add(dueTime);
        if (_checkDelays.Count < CheckLimit)
        {
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }

        CheckDelays.TrySetResult(_checkDelays.ToArray());
        return base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, period);
    }
}
