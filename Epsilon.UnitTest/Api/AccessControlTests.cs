using System.Net;
using System.Net.Http.Json;
using Epsilon.UnitTest.Api.Support;

namespace Epsilon.UnitTest.Api;

/// <summary>
/// Students only reach their own data, and teachers only that of the students in their course.
/// </summary>
public class AccessControlTests : ApiTest
{
    private const string EdubadgeUrl = "/api/document/download/edubadge/csv?from=2024-01-01&to=2024-12-31";

    public AccessControlTests()
    {
        foreach (var studentId in new[] { "101", "102", })
        {
            Api.Canvas.Submissions[studentId] = new[]
            {
                TestData.SubmissionEnrollment(1, TestData.Submission("essay", "2024-05-01T12:00:00Z", (TestData.AnalysisOutcome, 4))),
            };
        }
    }

    [Theory]
    [InlineData("/api/document/download/word?userId=102&from=2024-01-01&to=2024-12-31&domains=hbo-i-2018")]
    [InlineData("/api/document/download/supplement?userId=102&domains=hbo-i-2018")]
    [InlineData("/api/filter/participated-terms?studentId=102")]
    public async Task DataOfOtherStudent_ReturnsForbidden(string url)
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(HttpStatusCode.Forbidden, await client.GetAsync(url));
    }

    [Fact]
    public async Task EdubadgeCsv_ForStudent_ReturnsForbidden()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(HttpStatusCode.Forbidden, await client.PostAsJsonAsync(EdubadgeUrl, new[] { TestData.Bob.Id, }));
    }

    [Fact]
    public async Task EdubadgeCsv_WithStudentOutsideTheCourse_ReturnsForbidden()
    {
        using var client = Api.CreateClientFor(TestData.Teacher);

        await AssertStatus(HttpStatusCode.Forbidden, await client.PostAsJsonAsync(EdubadgeUrl, new[] { TestData.Bob.Id, 999, }));
    }

    [Theory]
    [InlineData("/api/document/download/word?userId=999&from=2024-01-01&to=2024-12-31&domains=hbo-i-2018")]
    [InlineData("/api/document/download/supplement?userId=999&domains=hbo-i-2018")]
    [InlineData("/api/filter/participated-terms?studentId=999")]
    public async Task DataOfStudentOutsideTheCourse_ForTeacher_ReturnsForbidden(string url)
    {
        using var client = Api.CreateClientFor(TestData.Teacher);

        await AssertStatus(HttpStatusCode.Forbidden, await client.GetAsync(url));
    }
}
