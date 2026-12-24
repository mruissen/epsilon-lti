using System.Net;

namespace Epsilon.Host.WebApi.TokenCheck;

/// <summary>
/// Asks Canvas who the owner of the access token is, which only works with an active token.
/// </summary>
public partial class CanvasTokenClient
{
    private const string OwnerPath = "v1/users/self";

    private readonly HttpClient _client;
    private readonly ILogger<CanvasTokenClient> _logger;

    public CanvasTokenClient(HttpClient client, ILogger<CanvasTokenClient> logger)
    {
        _client = client;
        _logger = logger;
    }

    /// <returns>True if the token is active, false if Canvas gave no clear answer, for example because of an outage or a wrong address.</returns>
    /// <exception cref="CanvasTokenInactiveException">Canvas rejected the token.</exception>
    public async Task<bool> CheckIsActive(CancellationToken cancellationToken)
    {
        var address = new Uri(_client.BaseAddress ?? throw new InvalidOperationException("No Canvas API address added to configurations"), OwnerPath);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);

        try
        {
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            // The token is not sent along with a redirect, so the answer to a redirected request says nothing about it.
            if (request.RequestUri == address)
            {
                if (response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType == "application/json")
                {
                    return true;
                }

                // Canvas names itself when it rejects a token. A proxy or another server that answers with a 401 does not.
                if (response.StatusCode == HttpStatusCode.Unauthorized && response.Headers.WwwAuthenticate.ToString().Contains("canvas-lms", StringComparison.Ordinal))
                {
                    throw CanvasTokenInactiveException.ForHost(address.Host);
                }
            }

            LogUnclearAnswer(address.Host, (int)response.StatusCode);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogUnreachable(exception, address.Host);
        }

        return false;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not check the Canvas token: {Host} answered with status {StatusCode}, which says nothing about the token")]
    private partial void LogUnclearAnswer(string host, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not check the Canvas token: {Host} could not be reached")]
    private partial void LogUnreachable(Exception exception, string host);
}
