using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Epsilon.UnitTest.Api.Support;

namespace Epsilon.UnitTest.Api;

/// <summary>
/// Rules that hold for the whole API: which endpoints exist, who may call them and from which origin.
/// </summary>
public class ApiContractTests : ApiTest
{
    /// <summary>Every endpoint with a valid request, as: method, route and url.</summary>
    public static readonly TheoryData<string, string, string> Endpoints = new TheoryData<string, string, string>
    {
        { "GET", "/api/Document/download/word", "/api/document/download/word?userId=101&from=2024-01-01&to=2024-12-31&domains=hbo-i-2018" },
        { "GET", "/api/Document/download/supplement", "/api/document/download/supplement?userId=101&domains=hbo-i-2018" },
        { "POST", "/api/Document/download/edubadge/csv", "/api/document/download/edubadge/csv?from=2024-01-01&to=2024-12-31" },
        { "GET", "/api/Filter/participated-terms", "/api/filter/participated-terms?studentId=101" },
        { "GET", "/api/Filter/accessible-students", "/api/filter/accessible-students" },
        { "GET", "/api/Learning/outcomes", "/api/learning/outcomes?studentId=101" },
        { "GET", "/api/Learning/domain/{name}", "/api/learning/domain/hbo-i-2018" },
        { "GET", "/api/Learning/domain/outcomes", "/api/learning/domain/outcomes" },
    };

    [Fact]
    public async Task Swagger_DescribesExactlyTheTestedEndpoints()
    {
        using var api = new EpsilonApi { Environment = "Development", };
        using var client = api.CreateAnonymousClient();

        var document = await ReadJson(await client.GetAsync("/swagger/v1/swagger.json"));

        // Fails when an endpoint is added, renamed or removed. Update the list above and add tests for the endpoint.
        var described = document.GetProperty("paths").EnumerateObject()
                                .SelectMany(static path => path.Value.EnumerateObject().Select(method => $"{method.Name.ToUpperInvariant()} {path.Name}"));
        var tested = Endpoints.Select(static e => $"{e.Data.Item1} {e.Data.Item2}");
        Assert.Equal(tested.Order(StringComparer.Ordinal), described.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("/swagger/v1/swagger.json")]
    [InlineData("/swagger/index.html")]
    public async Task Swagger_IsNotAvailableInProduction(string url)
    {
        using var client = Api.CreateAnonymousClient();

        await AssertStatus(HttpStatusCode.NotFound, await client.GetAsync(url));
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task WithoutToken_ReturnsUnauthorized(string method, string route, string url)
    {
        using var client = Api.CreateAnonymousClient();

        var response = await Send(client, method, url);

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{route} returned {response.StatusCode}");
        Assert.Empty(Api.Canvas.Requests);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task WithValidToken_ReturnsOk(string method, string route, string url)
    {
        Api.Canvas.Submissions["101"] = new[]
        {
            TestData.SubmissionEnrollment(1, TestData.Submission("essay", "2024-03-01T12:00:00Z", (TestData.AnalysisOutcome, 4))),
        };
        using var client = Api.CreateClientFor(TestData.Teacher);

        var response = await Send(client, method, url);

        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{route} returned {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("expired")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("platform")]
    [InlineData("malformed")]
    [InlineData("unsigned")]
    [InlineData("symmetric")]
    public async Task WithInvalidToken_ReturnsUnauthorized(string defect)
    {
        using var otherKey = RSA.Create(2048);
        var user = TestData.Alice.Id;
        var token = defect switch
        {
            "signature" => Api.Platform.IssueToken(user, signingKey: otherKey),
            "expired" => Api.Platform.IssueToken(user, expiresIn: TimeSpan.FromHours(-1)),
            "issuer" => Api.Platform.IssueToken(user, issuer: "https://other.test"),
            "audience" => Api.Platform.IssueToken(user, audience: "other-client"),
            "platform" => Api.Platform.IssueToken(user, platformId: "other-platform"),
            "unsigned" => Api.Platform.IssueToken(user, algorithm: "none"),
            "symmetric" => Api.Platform.IssueToken(user, algorithm: "HS256"),
            _ => "not-a-token",
        };
        using var client = Api.CreateClientWithToken(token);

        var response = await client.GetAsync("/api/learning/domain/outcomes");

        await AssertStatus(HttpStatusCode.Unauthorized, response);
    }

    [Theory]
    [InlineData(EpsilonApi.FrontendOrigin, true)]
    [InlineData("https://other.test", false)]
    public async Task Preflight_AllowsOnlyTheFrontend(string origin, bool allowed)
    {
        using var client = Api.CreateAnonymousClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/learning/domain/outcomes");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");

        var response = await client.SendAsync(request);

        Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins) && origins.Contains(origin));
    }

    private static async Task<HttpResponseMessage> Send(HttpClient client, string method, string url)
    {
        return method == "POST"
            ? await client.PostAsJsonAsync(url, new[] { TestData.Alice.Id, })
            : await client.GetAsync(url);
    }
}
