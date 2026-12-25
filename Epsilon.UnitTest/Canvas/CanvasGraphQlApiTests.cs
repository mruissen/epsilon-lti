using System.Net;
using System.Text.Json;
using Epsilon.Canvas;

namespace Epsilon.UnitTest.Canvas;

public sealed class CanvasGraphQlApiTests : IDisposable
{
    private readonly StubHandler _handler = new StubHandler();
    private readonly HttpClient _client;
    private readonly CanvasGraphQlApi _api;

    public CanvasGraphQlApiTests()
    {
        _client = new HttpClient(_handler) { BaseAddress = new Uri("https://canvas.test/api/"), };
        _api = new CanvasGraphQlApi(_client);
    }

    [Fact]
    public async Task Query_ReturnsTheData()
    {
        _handler.Content = """{ "data": { "course": { "_id": "7", "name": "Portfolio" } } }""";

        var data = await _api.Query("query { course }");

        Assert.Equal("7", data?.Course?.Id);
        Assert.Equal("Portfolio", data?.Course?.Name);
    }

    [Fact]
    public async Task Query_SendsValuesAsVariablesAndNotInTheQuery()
    {
        const string query = "query ($id: ID!) { legacyNode(_id: $id, type: User) { __typename } }";
        const string value = "1\") { secret } #";

        await _api.Query(query, new Dictionary<string, object> { { "id", value }, });

        Assert.Equal(new Uri("https://canvas.test/api/graphql"), _handler.Address);
        using var body = JsonDocument.Parse(_handler.Body!);
        Assert.Equal(query, body.RootElement.GetProperty("query").GetString());
        Assert.Equal(value, body.RootElement.GetProperty("variables").GetProperty("id").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Query_WhenCanvasRefuses_Throws(HttpStatusCode status)
    {
        _handler.Status = status;

        await Assert.ThrowsAsync<HttpRequestException>(() => _api.Query("query { course }"));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{ "errors": [{ "message": "refused" }] }""")]
    public async Task Query_WithoutData_ReturnsNull(string content)
    {
        _handler.Content = content;

        Assert.Null(await _api.Query("query { course }"));
    }

    [Fact]
    public async Task Query_WhenTheAnswerIsNotJson_Throws()
    {
        _handler.Content = "";

        await Assert.ThrowsAsync<JsonException>(() => _api.Query("query { course }"));
    }

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public string Content { get; set; } = "{}";

        public Uri? Address { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Address = request.RequestUri;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(Status) { Content = new StringContent(Content, System.Text.Encoding.UTF8, "application/json"), };
        }
    }
}
