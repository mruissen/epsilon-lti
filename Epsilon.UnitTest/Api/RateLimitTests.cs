using System.Net;
using Epsilon.Host.WebApi;
using Epsilon.UnitTest.Api.Support;

namespace Epsilon.UnitTest.Api;

public class RateLimitTests : ApiTest
{
    private const string Url = "/api/learning/domain/outcomes";

    [Fact]
    public async Task User_IsLimitedWithoutAffectingOthers()
    {
        using var alice = Api.CreateClientFor(TestData.Alice);
        using var bob = Api.CreateClientFor(TestData.Bob);

        var statuses = await SendAll(alice, RequestLimits.RequestsPerMinute + 1);

        // The limit starts again when the minute passes, so more than one can't be expected to be refused.
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
        Assert.Contains(HttpStatusCode.OK, statuses);
        await AssertStatus(HttpStatusCode.OK, await bob.GetAsync(Url));
    }

    [Fact]
    public async Task RequestsWithoutToken_AreLimited()
    {
        using var client = Api.CreateAnonymousClient();

        var statuses = await SendAll(client, RequestLimits.AnonymousRequestsPerMinute + 1);

        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
    }

    private static async Task<List<HttpStatusCode>> SendAll(HttpClient client, int count)
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < count; i++)
        {
            using var response = await client.GetAsync(Url);
            statuses.Add(response.StatusCode);
        }

        return statuses;
    }
}
