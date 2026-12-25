using System.Text.Json;
using Epsilon.Abstractions.Canvas.GraphQl;
using RestUser = Epsilon.Abstractions.Canvas.Rest.User;

namespace Epsilon.UnitTest.Canvas;

public class CanvasModelTests
{
    private const string Answer = """
        {
          "data": {
            "allCourses": [{ "_id": "8", "name": "Other" }],
            "legacyNode": {
              "enrollments": [{
                "type": "StudentEnrollment",
                "user": { "_id": "101", "name": "Student", "avatarUrl": "https://canvas.test/avatar.png" },
                "course": {
                  "_id": "7",
                  "name": "Portfolio",
                  "term": { "_id": "3", "name": "Autumn", "startAt": "2023-09-01T00:00:00Z", "endAt": "2024-02-01T00:00:00Z" },
                  "enrollmentsConnection": { "nodes": [{ "type": "TeacherEnrollment" }] },
                  "submissionsConnection": {
                    "nodes": [{
                      "submittedAt": "2023-10-01T00:00:00Z",
                      "postedAt": "2023-10-02T00:00:00Z",
                      "assignment": {
                        "name": "Project",
                        "htmlUrl": "https://canvas.test/assignments/1",
                        "modules": [{ "name": "Sprint 1" }],
                        "rubric": { "criteria": [{ "outcome": { "_id": 5, "title": "Analysis", "masteryPoints": 3 } }] }
                      },
                      "rubricAssessmentsConnection": { "nodes": [] },
                      "submissionHistoriesConnection": {
                        "nodes": [{
                          "attempt": 2,
                          "submittedAt": "2023-10-01T00:00:00Z",
                          "assignment": { "name": "Project" },
                          "rubricAssessmentsConnection": {
                            "nodes": [{
                              "assessmentRatings": [{
                                "points": 4,
                                "criterion": { "masteryPoints": 3, "outcome": { "_id": 5, "title": "Analysis", "masteryPoints": 3 } }
                              }]
                            }]
                          }
                        }]
                      }
                    }]
                  }
                }
              }]
            }
          }
        }
        """;

    private readonly GraphQlSchema _data = JsonSerializer.Deserialize<GraphQlQueryResponse>(Answer)!.Data!;

    [Fact]
    public void Enrollment_IsReadFromTheAnswer()
    {
        Assert.Equal("8", Assert.Single(_data.Courses!).Id);
        Assert.Null(_data.Course);

        var enrollment = Assert.Single(_data.LegacyNode!.Enrollments!);
        Assert.Equal("StudentEnrollment", enrollment.Type);
        Assert.Equal(new User("101", "Student", new Uri("https://canvas.test/avatar.png")), enrollment.User);
        Assert.Equal("7", enrollment.Course!.Id);
        Assert.Equal("Portfolio", enrollment.Course.Name);
        Assert.Equal(new EnrollmentTerm("Autumn", "3", Utc(2023, 9, 1), Utc(2024, 2, 1)), enrollment.Course.Term);
        Assert.Equal("TeacherEnrollment", Assert.Single(enrollment.Course.Enrollments!.Nodes).Type);
    }

    [Fact]
    public void Submission_IsReadFromTheAnswer()
    {
        var submission = GetSubmission();

        Assert.Equal(Utc(2023, 10, 1), submission.SubmittedAt);
        Assert.Equal(Utc(2023, 10, 2), submission.PostedAt);
        Assert.Empty(submission.RubricAssessments!.Nodes);
        Assert.Equal("Project", submission.Assignment!.Name);
        Assert.Equal(new Uri("https://canvas.test/assignments/1"), submission.Assignment.HtmlUrl);
        Assert.Equal("Sprint 1", Assert.Single(submission.Assignment.Modules!).Name);
        Assert.Equal(new Outcome(5, "Analysis", 3), Assert.Single(submission.Assignment.Rubric!.Criteria!).Outcome);
    }

    [Fact]
    public void Attempt_IsReadFromTheAnswer()
    {
        var attempt = Assert.Single(GetSubmission().SubmissionHistories!.Nodes);

        Assert.Equal(2, attempt.Attempt);
        Assert.Equal(Utc(2023, 10, 1), attempt.SubmittedAt);
        Assert.Equal("Project", attempt.Assignment!.Name);

        var rating = Assert.Single(Assert.Single(attempt.RubricAssessments!.Nodes).AssessmentRatings!);
        Assert.Equal(new AssessmentRating(new Criterion(3, new Outcome(5, "Analysis", 3)), 4), rating);
    }

    [Theory]
    [InlineData(2.9, 3d, false)]
    [InlineData(3d, 3d, true)]
    [InlineData(4d, 3d, true)]
    [InlineData(null, 3d, false)]
    [InlineData(3d, null, false)]
    public void Rating_IsMasteredFromTheMasteryPoints(double? points, double? masteryPoints, bool expected)
    {
        Assert.Equal(expected, new AssessmentRating(new Criterion(masteryPoints, null), points).IsMastery);
    }

    [Fact]
    public void Rating_WithoutCriterionIsNotMastered()
    {
        Assert.False(new AssessmentRating(null, 3).IsMastery);
    }

    [Fact]
    public void RestUser_IsReadFromTheAnswer()
    {
        var user = JsonSerializer.Deserialize<RestUser>("""{ "id": 101, "name": "Student", "login_id": "s101" }""");

        Assert.Equal(new RestUser("Student", 101, "s101"), user);
    }

    private static DateTime Utc(int year, int month, int day)
    {
        return new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc);
    }

    private Submission GetSubmission()
    {
        return Assert.Single(Assert.Single(_data.LegacyNode!.Enrollments!).Course!.Submissions!.Nodes);
    }
}
