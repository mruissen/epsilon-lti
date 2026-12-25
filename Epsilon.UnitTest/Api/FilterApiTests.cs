using System.Net;
using Epsilon.UnitTest.Api.Support;

namespace Epsilon.UnitTest.Api;

public class FilterApiTests : ApiTest
{
    [Fact]
    public async Task ParticipatedTerms_ReturnsStartedTermsNewestFirst()
    {
        Api.Canvas.Terms["101"] = new[]
        {
            TestData.TermEnrollment(1, "autumn", "2023-09-01T00:00:00Z", "2024-02-20T00:00:00Z"),
            TestData.TermEnrollment(2, "autumn", "2023-09-01T00:00:00Z", "2024-02-20T00:00:00Z"),
            TestData.TermEnrollment(TestData.CourseId, "spring", "2024-02-01T00:00:00Z", "2024-07-31T00:00:00Z"),
            TestData.TermEnrollment(3, "future", "2999-09-01T00:00:00Z", "3000-01-31T00:00:00Z"),
            TestData.TermEnrollment(4, "undated", null, null),
        };
        using var client = Api.CreateClientFor(TestData.Alice);

        var terms = (await ReadJson(await client.GetAsync("/api/filter/participated-terms?studentId=101"))).EnumerateArray().ToList();

        // Terms that have not started are left out, and so are duplicates and terms without dates.
        Assert.Equal(new[] { "spring", "autumn", }, terms.Select(static t => t.GetProperty("_id").GetString()));
        Assert.Equal("Term spring", terms[0].GetProperty("name").GetString());
        Assert.Equal(Utc(2024, 7, 31), terms[0].GetProperty("endAt").GetDateTime().ToUniversalTime());

        // An older term ends where the next one starts, so that terms never overlap.
        Assert.Equal(Utc(2023, 9, 1), terms[1].GetProperty("startAt").GetDateTime().ToUniversalTime());
        Assert.Equal(Utc(2024, 2, 1), terms[1].GetProperty("endAt").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public async Task ParticipatedTerms_OpenedFromAnOlderCourse_ReturnsLaterTermsToo()
    {
        Api.Canvas.Terms["101"] = new[]
        {
            TestData.TermEnrollment(TestData.CourseId, "semester-5", "2024-02-01T00:00:00Z", "2024-07-31T00:00:00Z"),
            TestData.TermEnrollment(2, "semester-6", "2024-09-01T00:00:00Z", "2025-01-31T00:00:00Z"),
        };
        using var client = Api.CreateClientFor(TestData.Alice);

        var terms = await ReadJson(await client.GetAsync("/api/filter/participated-terms?studentId=101"));

        Assert.Equal(new[] { "semester-6", "semester-5", }, terms.EnumerateArray().Select(static t => t.GetProperty("_id").GetString()));
    }

    [Fact]
    public async Task ParticipatedTerms_OfStudentWithoutEnrollments_ReturnsEmptyList()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        var terms = await ReadJson(await client.GetAsync("/api/filter/participated-terms?studentId=101"));

        Assert.Empty(terms.EnumerateArray());
    }

    [Fact]
    public async Task ParticipatedTerms_WithoutCourseInToken_ReturnsTermsUntilNow()
    {
        Api.Canvas.Terms["101"] = new[]
        {
            TestData.TermEnrollment(1, "past", "2023-09-01T00:00:00Z", "2024-02-20T00:00:00Z"),
            TestData.TermEnrollment(2, "future", "2999-09-01T00:00:00Z", "3000-02-20T00:00:00Z"),
        };
        using var client = Api.CreateClientWithToken(Api.Platform.IssueToken(TestData.Alice.Id, withCustomClaims: false));

        var terms = await ReadJson(await client.GetAsync("/api/filter/participated-terms?studentId=101"));

        Assert.Equal("past", Assert.Single(terms.EnumerateArray()).GetProperty("_id").GetString());
    }

    [Fact]
    public async Task ParticipatedTerms_WithoutStudentId_ReturnsBadRequest()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(HttpStatusCode.BadRequest, await client.GetAsync("/api/filter/participated-terms"));
    }

    [Fact]
    public async Task AccessibleStudents_ForTeacher_ReturnsUniqueStudentsOfAllPagesByName()
    {
        Api.Canvas.CourseEnrollmentPages.Add(new[] { TestData.CourseEnrollment(TestData.Alice), });
        Api.Canvas.CourseEnrollmentPages.Add(new[] { TestData.CourseEnrollment(new TestUser(103, "Aaron", "aaron@student.test")), });
        using var client = Api.CreateClientFor(TestData.Teacher);

        var students = (await ReadJson(await client.GetAsync("/api/filter/accessible-students"))).EnumerateArray().ToList();

        Assert.Equal(new[] { "Aaron", "Alice", "Bob", }, students.Select(static s => s.GetProperty("name").GetString()));
        Assert.Equal(TestData.Alice.Id, students[1].GetProperty("id").GetInt32());
        Assert.Equal(TestData.Alice.LoginId, students[1].GetProperty("login_id").GetString());
    }

    [Fact]
    public async Task AccessibleStudents_QueriesTheConfiguredCanvasAddress()
    {
        using var client = Api.CreateClientFor(TestData.Teacher);

        await AssertStatus(HttpStatusCode.OK, await client.GetAsync("/api/filter/accessible-students"));

        var request = Assert.Single(Api.Canvas.Requests);
        Assert.Equal($"https://canvas.test/api/v1/courses/{TestData.CourseId}/enrollments?per_page=100", request.Uri.AbsoluteUri);
    }

    [Fact]
    public async Task AccessibleStudents_ForStudent_ReturnsOnlyThemselves()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        var students = await ReadJson(await client.GetAsync("/api/filter/accessible-students"));

        Assert.Equal(TestData.Alice.Id, Assert.Single(students.EnumerateArray()).GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task AccessibleStudents_WhenCanvasFails_ReturnsServerError()
    {
        Api.Canvas.Failure = HttpStatusCode.BadGateway;
        using var client = Api.CreateClientFor(TestData.Teacher);

        await AssertStatus(HttpStatusCode.InternalServerError, await client.GetAsync("/api/filter/accessible-students"));
    }

    private static DateTime Utc(int year, int month, int day)
    {
        return new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc);
    }
}
