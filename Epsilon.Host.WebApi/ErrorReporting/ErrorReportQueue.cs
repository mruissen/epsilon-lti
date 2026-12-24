using System.Threading.Channels;

namespace Epsilon.Host.WebApi.ErrorReporting;

/// <summary>
/// Reports that wait to be sent, so logging an error never has to wait for the webhook.
/// </summary>
public class ErrorReportQueue
{
    public const int Capacity = 100;

    // During a flood of errors the first ones tell what went wrong, so drop the later ones.
    private readonly Channel<ErrorReport> _reports = Channel.CreateBounded<ErrorReport>(new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropWrite, });

    public void Add(ErrorReport report)
    {
        _reports.Writer.TryWrite(report);
    }

    public IAsyncEnumerable<ErrorReport> ReadAll(CancellationToken cancellationToken)
    {
        return _reports.Reader.ReadAllAsync(cancellationToken);
    }
}
