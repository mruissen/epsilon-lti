using System.Net;
using Epsilon.Services;

namespace Epsilon.UnitTest.Services;

public sealed class EpsilonCanvasHttpClientTests : IDisposable
{
    private readonly StubHandler _handler = new StubHandler();
    private readonly HttpClient _http;
    private readonly EpsilonCanvasHttpClient _client;

    public EpsilonCanvasHttpClientTests()
    {
        _http = new HttpClient(_handler) { BaseAddress = new Uri("https://canvas.test/api/"), };
        _client = new EpsilonCanvasHttpClient(_http);
    }

    [Fact]
    public async Task Request_SendsMethodPathBodyAndUserAgent()
    {
        using var body = new StringContent("body");

        using var response = await _client.Request(HttpMethod.Post, "v1/courses", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("POST https://canvas.test/api/v1/courses Epsilon body", _handler.Received);
    }

    [Fact]
    public async Task Request_WithErrorResponse_Throws()
    {
        _handler.Status = HttpStatusCode.NotFound;

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => _client.Request(HttpMethod.Get, "v1/courses", null));

        Assert.Equal(HttpStatusCode.NotFound, exception.StatusCode);
    }

    public void Dispose()
    {
        _http.Dispose();
        _handler.Dispose();
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public string? Received { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Received = $"{request.Method} {request.RequestUri} {request.Headers.UserAgent} {body}";

            return new HttpResponseMessage(Status);
        }
    }
}
