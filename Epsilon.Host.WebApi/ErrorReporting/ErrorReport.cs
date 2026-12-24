namespace Epsilon.Host.WebApi.ErrorReporting;

/// <summary>
/// The JSON that the webhook expects.
/// </summary>
public record ErrorReport(
    string Message,
    DateTimeOffset TimeUtc,
    string Level,
    string Category,
    string EventId,
    string EventName,
    string Exception,
    string ServerDomain
);
