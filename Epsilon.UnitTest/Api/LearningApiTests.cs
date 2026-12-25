using System.Net;
using System.Text.Json;
using Epsilon.UnitTest.Api.Support;

namespace Epsilon.UnitTest.Api;

public class LearningApiTests : ApiTest
{
    [Fact]
    public async Task Outcomes_ReturnsSubmissionsWithCriteriaAndResults()
    {
        Api.Canvas.Submissions["101"] = new[]
        {
            TestData.SubmissionEnrollment(1,
                TestData.Submission("essay", "2024-03-01T12:00:00Z", (TestData.AnalysisOutcome, 4), (TestData.UnknownOutcome, 2)),
                TestData.Submission("draft", "2024-02-01T12:00:00Z", (TestData.DesignOutcome, null))),
        };
        using var client = Api.CreateClientFor(TestData.Alice);

        var submissions = (await ReadJson(await client.GetAsync("/api/learning/outcomes?studentId=101"))).EnumerateArray().ToList();

        Assert.Equal(2, submissions.Count);

        var essay = submissions[0];
        Assert.Equal("essay", essay.GetProperty("assignment").GetString());
        Assert.Equal("https://canvas.test/assignments/essay", essay.GetProperty("assignmentUrl").GetString());
        Assert.Equal(new DateTime(2024, 3, 1, 12, 0, 0, DateTimeKind.Utc), essay.GetProperty("submittedAt").GetDateTime().ToUniversalTime());

        // Outcomes that are not part of a learning domain are left out.
        var criterion = Assert.Single(essay.GetProperty("criteria").EnumerateArray());
        Assert.Equal(TestData.AnalysisOutcome, criterion.GetProperty("id").GetInt32());
        Assert.Equal(3, criterion.GetProperty("masteryPoints").GetDouble());
        var result = Assert.Single(essay.GetProperty("results").EnumerateArray());
        Assert.Equal(4, result.GetProperty("grade").GetDouble());
        Assert.Equal("Analyse requirements", result.GetProperty("outcome").GetProperty("name").GetString());

        // An outcome without points has a criterion, but no result yet.
        Assert.Single(submissions[1].GetProperty("criteria").EnumerateArray());
        Assert.Empty(submissions[1].GetProperty("results").EnumerateArray());
    }

    [Fact]
    public async Task Outcomes_WithMultipleAttempts_ReturnsDateOfLastAttempt()
    {
        Api.Canvas.Submissions["101"] = new[]
        {
            TestData.SubmissionEnrollment(1, TestData.Submission("essay", new[]
            {
                ("2024-03-01T12:00:00Z", new (int, double?)[] { (TestData.AnalysisOutcome, 2), }),
                ("2024-04-01T12:00:00Z", new (int, double?)[] { (TestData.AnalysisOutcome, 4), }),
            })),
        };
        using var client = Api.CreateClientFor(TestData.Alice);

        var submissions = await ReadJson(await client.GetAsync("/api/learning/outcomes?studentId=101"));

        var submission = Assert.Single(submissions.EnumerateArray());
        Assert.Equal(new DateTime(2024, 4, 1, 12, 0, 0, DateTimeKind.Utc), submission.GetProperty("submittedAt").GetDateTime().ToUniversalTime());
        Assert.Equal(4, Assert.Single(submission.GetProperty("results").EnumerateArray()).GetProperty("grade").GetDouble());
    }

    [Fact]
    public async Task Outcomes_WithUngradedLastAttempt_KeepsTheEarlierGrade()
    {
        Api.Canvas.Submissions["101"] = new[]
        {
            TestData.SubmissionEnrollment(1, TestData.Submission("essay", new[]
            {
                ("2024-03-01T12:00:00Z", new (int, double?)[] { (TestData.AnalysisOutcome, 2), }),
                ("2024-04-01T12:00:00Z", new (int, double?)[] { (TestData.AnalysisOutcome, null), }),
            })),
        };

        var submission = Assert.Single(await GetOutcomes());

        Assert.Equal(2, Assert.Single(submission.GetProperty("results").EnumerateArray()).GetProperty("grade").GetDouble());
    }

    [Fact]
    public async Task Outcomes_WithMoreSubmissionsThanOnePage_ReturnsAll()
    {
        var submissions = Enumerable.Range(0, 250)
                                    .Select(static i => TestData.Submission($"essay-{i}", "2024-03-01T12:00:00Z", (TestData.AnalysisOutcome, 4)))
                                    .ToArray();
        Api.Canvas.Submissions["101"] = new[] { TestData.SubmissionEnrollment(1, submissions), TestData.SubmissionEnrollment(2, submissions[0]), };

        var names = (await GetOutcomes()).Select(static s => s.GetProperty("assignment").GetString()).ToList();

        Assert.Equal(251, names.Count);
        Assert.Equal(250, names.Distinct().Count());
    }

    [Fact]
    public async Task Outcomes_WhenRubricChangedAfterGrading_StillReturnsTheResult()
    {
        // Canvas has no criterion for the rating anymore, and the rubric has no such outcome.
        var rating = new { points = 4.0, criterion = (object?)null, outcome = new { _id = $"{TestData.AnalysisOutcome}", masteryPoints = 3.0, }, };
        Api.Canvas.Submissions["101"] = new[] { TestData.SubmissionEnrollment(1, SubmissionWithRating("2024-03-01T12:00:00Z", null, rating)), };

        var submission = Assert.Single(await GetOutcomes());

        var criterion = Assert.Single(submission.GetProperty("criteria").EnumerateArray());
        Assert.Equal(TestData.AnalysisOutcome, criterion.GetProperty("id").GetInt32());
        Assert.Equal(3, criterion.GetProperty("masteryPoints").GetDouble());
        Assert.Equal(4, Assert.Single(submission.GetProperty("results").EnumerateArray()).GetProperty("grade").GetDouble());
    }

    [Fact]
    public async Task Outcomes_GradedWithoutSubmitting_UsesTheDateOfTheGrade()
    {
        var rating = new { points = 4.0, outcome = new { _id = $"{TestData.AnalysisOutcome}", masteryPoints = 3.0, }, };
        Api.Canvas.Submissions["101"] = new[]
        {
            TestData.SubmissionEnrollment(1,
                SubmissionWithRating(null, "2024-05-01T12:00:00Z", rating),
                SubmissionWithRating(null, "2024-05-01T12:00:00Z", null, "missed")),
        };

        // Work that was neither submitted nor assessed is left out.
        var submission = Assert.Single(await GetOutcomes());

        Assert.Equal(new DateTime(2024, 5, 1, 12, 0, 0, DateTimeKind.Utc), submission.GetProperty("submittedAt").GetDateTime().ToUniversalTime());
        Assert.Contains("\"submittedSince\":null", Api.Canvas.Requests.Single(static r => r.Uri.AbsolutePath == "/api/graphql").Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Outcomes_WithTwoEnrollmentsInOneCourse_ReturnsSubmissionsOnce()
    {
        var enrollment = TestData.SubmissionEnrollment(1, TestData.Submission("essay", "2024-03-01T12:00:00Z", (TestData.AnalysisOutcome, 4)));
        Api.Canvas.Submissions["101"] = new[] { enrollment, enrollment, };
        using var client = Api.CreateClientFor(TestData.Alice);

        var submissions = await ReadJson(await client.GetAsync("/api/learning/outcomes?studentId=101"));

        Assert.Single(submissions.EnumerateArray());
    }

    [Fact]
    public async Task Outcomes_QueriesCanvasWithTheConfiguredAccessToken()
    {
        Api.Canvas.Submissions["101"] = Array.Empty<object>();
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(HttpStatusCode.OK, await client.GetAsync("/api/learning/outcomes?studentId=101"));

        Assert.NotEmpty(Api.Canvas.Requests);
        Assert.All(Api.Canvas.Requests, static r => Assert.Equal($"Bearer {EpsilonApi.CanvasAccessToken}", r.Authorization));
    }

    [Fact]
    public async Task Outcomes_OfStudentInCourse_AreAvailableToTeacher()
    {
        Api.Canvas.Submissions["102"] = Array.Empty<object>();
        using var client = Api.CreateClientFor(TestData.Teacher);

        await AssertStatus(HttpStatusCode.OK, await client.GetAsync("/api/learning/outcomes?studentId=102"));
    }

    [Theory]
    [InlineData(false, 102)]
    [InlineData(false, 999)]
    [InlineData(true, 999)]
    public async Task Outcomes_OfInaccessibleStudent_ReturnsForbidden(bool asTeacher, int studentId)
    {
        Api.Canvas.Submissions[$"{studentId}"] = Array.Empty<object>();
        using var client = Api.CreateClientFor(asTeacher
            ? TestData.Teacher
            : TestData.Alice);

        var response = await client.GetAsync($"/api/learning/outcomes?studentId={studentId}");

        await AssertStatus(HttpStatusCode.Forbidden, response);
        Assert.DoesNotContain(Api.Canvas.Requests, static r => r.Uri.AbsolutePath == "/api/graphql");
    }

    [Fact]
    public async Task Outcomes_WithoutEnrollments_ReturnsServerError()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(HttpStatusCode.InternalServerError, await client.GetAsync("/api/learning/outcomes?studentId=101"));
    }

    [Fact]
    public async Task Outcomes_WithIncompleteCanvasData_ReturnsWhatIsAvailable()
    {
        Api.Canvas.Submissions["101"] = new object[]
        {
            new { course = (object?)null, },
            new { course = new { _id = "1", submissionsConnection = (object?)null, }, },
            TestData.SubmissionEnrollment(2,
                new
                {
                    assignment = new { name = "without rubric", htmlUrl = "https://canvas.test/assignments/1", },
                    submissionHistoriesConnection = new { nodes = new[] { new { submittedAt = "2024-03-01T12:00:00Z", rubricAssessmentsConnection = new { nodes = Array.Empty<object>(), }, }, }, },
                },
                new
                {
                    assignment = new { name = "without outcome", htmlUrl = "https://canvas.test/assignments/2", rubric = new { criteria = new[] { new { outcome = (object?)null, }, }, }, },
                    submissionHistoriesConnection = new { nodes = new[] { new { submittedAt = "2024-03-01T12:00:00Z", rubricAssessmentsConnection = new { nodes = Array.Empty<object>(), }, }, }, },
                }),
        };
        using var client = Api.CreateClientFor(TestData.Alice);

        var submissions = (await ReadJson(await client.GetAsync("/api/learning/outcomes?studentId=101"))).EnumerateArray().ToList();

        Assert.Equal(new[] { "without rubric", "without outcome", }, submissions.Select(static s => s.GetProperty("assignment").GetString()));
        Assert.All(submissions, static s => Assert.Empty(s.GetProperty("criteria").EnumerateArray()));
        Assert.All(submissions, static s => Assert.Empty(s.GetProperty("results").EnumerateArray()));
    }

    [Fact]
    public async Task Outcomes_WithoutStudentId_ReturnsBadRequest()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(HttpStatusCode.BadRequest, await client.GetAsync("/api/learning/outcomes"));
    }

    [Fact]
    public async Task Outcomes_WhenCanvasFails_ReturnsServerError()
    {
        Api.Canvas.Failure = HttpStatusCode.BadGateway;
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(HttpStatusCode.InternalServerError, await client.GetAsync("/api/learning/outcomes?studentId=101"));
    }

    [Fact]
    public async Task Domain_ReturnsRowsColumnsAndValues()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        var domain = await ReadJson(await client.GetAsync($"/api/learning/domain/{TestData.TwoAxisDomain}"));

        Assert.Equal(TestData.TwoAxisDomain, domain.GetProperty("id").GetString());
        Assert.Equal(new[] { "analysis", "design", }, TypeIds(domain, "rowsSet"));
        Assert.Equal(new[] { "software", }, TypeIds(domain, "columnsSet"));
        Assert.Equal(new[] { "level-1", "level-2", }, TypeIds(domain, "valuesSet"));

        var analysis = domain.GetProperty("rowsSet").GetProperty("types").EnumerateArray()
                             .Single(static t => t.GetProperty("id").GetString() == "analysis");
        Assert.Equal("Analysis & Advice", analysis.GetProperty("name").GetString());
        Assert.Equal("A", analysis.GetProperty("shortName").GetString());
        Assert.Equal(1, analysis.GetProperty("order").GetInt32());
        Assert.False(analysis.TryGetProperty("sets", out _));
    }

    [Fact]
    public async Task Domain_WithOneAxis_HasNoColumns()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        var domain = await ReadJson(await client.GetAsync($"/api/learning/domain/{TestData.OneAxisDomain}"));

        Assert.Equal(new[] { "skill", }, TypeIds(domain, "rowsSet"));
        Assert.Equal(JsonValueKind.Null, domain.GetProperty("columnsSet").ValueKind);
    }

    [Fact]
    public async Task Domain_ThatDoesNotExist_ReturnsNotFound()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(HttpStatusCode.NotFound, await client.GetAsync("/api/learning/domain/unknown"));
    }

    [Fact]
    public async Task DomainOutcomes_ReturnsAllOutcomes()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        var outcomes = (await ReadJson(await client.GetAsync("/api/learning/domain/outcomes")))
                       .EnumerateArray().ToDictionary(static o => o.GetProperty("id").GetInt32());

        Assert.Equal(new[] { TestData.AnalysisOutcome, TestData.DesignOutcome, TestData.SkillOutcome, }, outcomes.Keys.Order());

        var analysis = outcomes[TestData.AnalysisOutcome];
        Assert.Equal("Analyse requirements", analysis.GetProperty("name").GetString());
        Assert.Equal("Analyse requirements description", analysis.GetProperty("description").GetString());
        Assert.Equal("analysis", analysis.GetProperty("row").GetProperty("id").GetString());
        Assert.Equal("software", analysis.GetProperty("column").GetProperty("id").GetString());
        Assert.Equal("level-2", analysis.GetProperty("value").GetProperty("id").GetString());
        Assert.Equal(TestData.TwoAxisDomain, analysis.GetProperty("domain").GetProperty("id").GetString());
        Assert.False(analysis.TryGetProperty("tenantId", out _));

        Assert.Equal(JsonValueKind.Null, outcomes[TestData.SkillOutcome].GetProperty("column").ValueKind);
    }

    private async Task<List<JsonElement>> GetOutcomes()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        return (await ReadJson(await client.GetAsync("/api/learning/outcomes?studentId=101"))).EnumerateArray().ToList();
    }

    private static object SubmissionWithRating(string? submittedAt, string? gradedAt, object? rating, string name = "essay")
    {
        return new
        {
            assignment = new { name, htmlUrl = $"https://canvas.test/assignments/{name}", rubric = new { criteria = Array.Empty<object>(), }, },
            submissionHistoriesConnection = new
            {
                nodes = new[]
                {
                    new
                    {
                        submittedAt,
                        gradedAt,
                        rubricAssessmentsConnection = new { nodes = rating == null ? Array.Empty<object>() : new object[] { new { assessmentRatings = new[] { rating, }, }, }, },
                    },
                },
            },
        };
    }

    private static IEnumerable<string?> TypeIds(JsonElement domain, string set)
    {
        return domain.GetProperty(set).GetProperty("types").EnumerateArray()
                     .Select(static t => t.GetProperty("id").GetString())
                     .Order(StringComparer.Ordinal);
    }
}
