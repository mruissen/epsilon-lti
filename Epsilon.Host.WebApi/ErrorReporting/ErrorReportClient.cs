using System.Text.Json;
using Epsilon.Host.WebApi.Options;
using Microsoft.Extensions.Options;

namespace Epsilon.Host.WebApi.ErrorReporting;

/// <summary>
/// Sends reports to the webhook, which stores and emails them.
/// </summary>
public class ErrorReportClient
{
    // The webhook expects the names as they are written in the report.
    private static readonly JsonSerializerOptions s_jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = null, };

    private readonly HttpClient _client;
    private readonly ErrorReportingOptions _options;

    public ErrorReportClient(HttpClient client, IOptions<ErrorReportingOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _client = client;
        _options = options.Value;
    }

    public async Task Send(ErrorReport report, CancellationToken cancellationToken)
    {
        using var response = await _client.PostAsJsonAsync(_options.WebhookUrl, report, s_jsonOptions, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
