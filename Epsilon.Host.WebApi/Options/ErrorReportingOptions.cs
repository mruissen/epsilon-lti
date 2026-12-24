namespace Epsilon.Host.WebApi.Options;

/// <summary>
/// Options for reporting the errors of the API.
/// </summary>
public class ErrorReportingOptions
{
    /// <summary>
    /// Webhook that receives, stores and emails the errors.
    /// Anyone who knows this address can send reports, so treat it as a secret. Without it, errors are only logged.
    /// </summary>
    public Uri? WebhookUrl { get; set; }
}
