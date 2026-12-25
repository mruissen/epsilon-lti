using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Epsilon.Abstractions;
using Epsilon.Abstractions.Services;
using Tpcly.Canvas.Abstractions.Rest;

namespace Epsilon.Services;

public class LearningOutcomeCanvasResultService : ILearningOutcomeCanvasResultService
{
    private const string SubmissionsFields = @"
        submissionsConnection(
          studentIds: [$studentIds]
          filter: {submittedSince: $submittedSince}
          orderBy: [{field: _id, direction: ascending}]
          first: 100
          after: $after
        ) {
          pageInfo {
            hasNextPage
            endCursor
          }
          nodes {
            assignment {
              htmlUrl
              name
              rubric {
                criteria {
                  outcome {
                    _id
                    masteryPoints
                  }
                }
              }
            }
            submissionHistoriesConnection {
              nodes {
                attempt
                submittedAt
                gradedAt
                rubricAssessmentsConnection {
                  nodes {
                    assessmentRatings {
                      points
                      outcome {
                        _id
                        masteryPoints
                      }
                      criterion {
                        outcome {
                          _id
                          masteryPoints
                        }
                      }
                    }
                  }
                }
              }
            }
          }
        }
    ";

    private const string Query = @"
        query GetSubmissions($studentIds: ID!, $submittedSince: DateTime, $after: String) {
          legacyNode(_id: $studentIds, type: User) {
            ... on User {
              enrollments {
                course {
                  _id" + SubmissionsFields + @"
                }
              }
            }
          }
        }
    ";

    private const string NextPageQuery = @"
        query GetNextSubmissions($courseId: ID!, $studentIds: ID!, $submittedSince: DateTime, $after: String) {
          course(id: $courseId) {
            _id" + SubmissionsFields + @"
          }
        }
    ";

    private static readonly JsonSerializerOptions s_jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

    private readonly IEpsilonCanvasHttpClient _canvasClient;
    private readonly ICanvasRestApi _canvasRestApi;
    private readonly ILearningDomainService _learningDomainService;

    public LearningOutcomeCanvasResultService(
        IEpsilonCanvasHttpClient canvasClient,
        ICanvasRestApi canvasRestApi,
        ILearningDomainService learningDomainService
    )
    {
        _canvasClient = canvasClient;
        _canvasRestApi = canvasRestApi;
        _learningDomainService = learningDomainService;
    }

    public async IAsyncEnumerable<LearningDomainSubmission> GetSubmissions(string studentId, DateTime? submittedSince = null)
    {
        // Without a date, Canvas also returns work that was graded without being submitted.
        var variables = new Dictionary<string, object?>
        {
            { "studentIds", studentId },
            { "submittedSince", submittedSince?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
            { "after", null },
        };

        var responseTask = SendQuery(Query, variables);
        var domainOutcomesTask = _learningDomainService.GetOutcomes();

        await Task.WhenAll(responseTask, domainOutcomesTask);

        var enrollments = (await responseTask)?.LegacyNode?.Enrollments ?? throw new HttpRequestException("No Enrollments are given");
        var domainOutcomes = (await domainOutcomesTask).OfType<LearningDomainOutcome>().DistinctBy(static o => o.Id).ToDictionary(static o => o.Id);

        foreach (var course in enrollments.Select(static e => e.Course).OfType<CanvasCourse>().DistinctBy(static c => c.Id))
        {
            var courseSubmissions = await GetAllSubmissions(course, variables);

            foreach (var submissions in courseSubmissions.GroupBy(static s => s.Assignment?.HtmlUrl))
            {
                var submission = CreateSubmission(submissions.First().Assignment, submissions, domainOutcomes);
                if (submission != null)
                    yield return submission;
            }
        }
    }

    public async Task<IEnumerable<User>?> SearchUsers(int accountId, string query)
    {
        return await _canvasRestApi.Accounts.GetUsers(accountId, query);
    }

    private async Task<List<CanvasSubmission>> GetAllSubmissions(CanvasCourse course, Dictionary<string, object?> variables)
    {
        var page = course.SubmissionsConnection;
        var submissions = new List<CanvasSubmission>(page?.Nodes ?? []);

        while (page?.PageInfo is { HasNextPage: true, EndCursor: not null, })
        {
            var data = await SendQuery(NextPageQuery, new Dictionary<string, object?>(variables)
            {
                ["courseId"] = course.Id,
                ["after"] = page.PageInfo.EndCursor,
            });

            // Fail instead of showing an incomplete list as if it were complete.
            page = data?.Course?.SubmissionsConnection ?? throw new HttpRequestException("The next page of submissions is missing");
            submissions.AddRange(page.Nodes ?? []);
        }

        return submissions;
    }

    private async Task<CanvasData?> SendQuery(string query, Dictionary<string, object?> variables)
    {
        using var content = JsonContent.Create(new { query, variables, });
        using var response = await _canvasClient.Request(HttpMethod.Post, "graphql", content);

        return (await response.Content.ReadFromJsonAsync<CanvasResponse>(s_jsonOptions))?.Data;
    }

    private static LearningDomainSubmission? CreateSubmission(
        CanvasAssignment? assignment,
        IEnumerable<CanvasSubmission> submissions,
        Dictionary<int, LearningDomainOutcome> domainOutcomes
    )
    {
        // Canvas lists the attempts from old to new.
        var attempts = submissions.SelectMany(static s => s.SubmissionHistoriesConnection?.Nodes ?? [])
                                  .OrderByDescending(static a => a.SubmittedAt ?? a.GradedAt)
                                  .ThenByDescending(static a => a.Attempt)
                                  .ToList();

        // The newest grade of every outcome counts. An attempt that isn't graded yet keeps the earlier grade.
        // Canvas has no criterion for a rating when the rubric changed after grading, but still knows the outcome.
        var ratings = attempts.SelectMany(static a => a.RubricAssessmentsConnection?.Nodes ?? [])
                              .SelectMany(static a => a.AssessmentRatings ?? [])
                              .Where(static r => r.Points != null)
                              .Select(static r => (Outcome: r.Outcome ?? r.Criterion?.Outcome, r.Points))
                              .Where(r => r.Outcome != null && domainOutcomes.ContainsKey(r.Outcome.Id))
                              .DistinctBy(static r => r.Outcome!.Id)
                              .ToList();

        var newestAttempt = attempts.FirstOrDefault();
        if (newestAttempt?.SubmittedAt == null && ratings.Count == 0)
            return null;

        var criteria = (assignment?.Rubric?.Criteria ?? [])
                       .Select(static c => c.Outcome)
                       .OfType<CanvasOutcome>()
                       .Where(o => domainOutcomes.ContainsKey(o.Id))
                       .Concat(ratings.Select(static r => r.Outcome!))
                       .DistinctBy(static o => o.Id)
                       .Select(static o => new LearningDomainCriteria(o.Id, o.MasteryPoints))
                       .ToList();

        return new LearningDomainSubmission(
            assignment?.Name,
            assignment?.HtmlUrl,
            newestAttempt?.SubmittedAt ?? newestAttempt?.GradedAt ?? new DateTime(),
            criteria,
            ratings.Select(r => new LearningDomainOutcomeRecord(domainOutcomes[r.Outcome!.Id], r.Points)).ToList()
        );
    }
}
