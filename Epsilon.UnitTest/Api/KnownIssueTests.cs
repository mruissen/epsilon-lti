using System.Net;
using Epsilon.UnitTest.Api.Support;

// The analyzers reject skipped tests, but these are skipped on purpose to keep the issues visible.
#pragma warning disable xUnit1004

namespace Epsilon.UnitTest.Api;

/// <summary>
/// Tests that describe how the API should behave, but currently doesn't.
/// Remove the skip reason together with the fix.
/// </summary>
public class KnownIssueTests : ApiTest
{
    public KnownIssueTests()
    {
        Api.Canvas.Submissions["101"] = new[]
        {
            TestData.SubmissionEnrollment(1, TestData.Submission("essay", "2024-05-01T12:00:00Z", (TestData.AnalysisOutcome, 4))),
        };
    }

    [Fact(Skip = "KpiMatrixComponent can not calculate its header height without submissions.")]
    public async Task Word_WithoutSubmissionsInPeriod_ReturnsDocument()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(
            HttpStatusCode.OK,
            await client.GetAsync("/api/document/download/word?userId=101&from=2020-01-01&to=2020-12-31&domains=hbo-i-2018"));
    }
}
