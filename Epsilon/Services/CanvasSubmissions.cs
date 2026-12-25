using System.Text.Json.Serialization;

namespace Epsilon.Services;

// The answer of Canvas to the queries of LearningOutcomeCanvasResultService.
// The Canvas package has no paging information, and no outcome on a rating.

#pragma warning disable CA1812 // The JSON serializer creates these.

internal sealed record CanvasResponse(CanvasData? Data);

internal sealed record CanvasData(CanvasUser? LegacyNode, CanvasCourse? Course);

internal sealed record CanvasUser(IReadOnlyList<CanvasEnrollment>? Enrollments);

internal sealed record CanvasEnrollment(CanvasCourse? Course);

internal sealed record CanvasCourse(
    [property: JsonPropertyName("_id")] string? Id,
    CanvasConnection<CanvasSubmission>? SubmissionsConnection
);

internal sealed record CanvasConnection<T>(IReadOnlyList<T>? Nodes, CanvasPageInfo? PageInfo);

internal sealed record CanvasPageInfo(bool HasNextPage, string? EndCursor);

internal sealed record CanvasSubmission(CanvasAssignment? Assignment, CanvasConnection<CanvasAttempt>? SubmissionHistoriesConnection);

internal sealed record CanvasAssignment(Uri? HtmlUrl, string? Name, CanvasRubric? Rubric);

internal sealed record CanvasRubric(IReadOnlyList<CanvasCriterion>? Criteria);

internal sealed record CanvasCriterion(CanvasOutcome? Outcome);

internal sealed record CanvasOutcome([property: JsonPropertyName("_id")] int Id, double? MasteryPoints);

internal sealed record CanvasAttempt(
    int? Attempt,
    DateTime? SubmittedAt,
    DateTime? GradedAt,
    CanvasConnection<CanvasAssessment>? RubricAssessmentsConnection
);

internal sealed record CanvasAssessment(IReadOnlyList<CanvasRating>? AssessmentRatings);

internal sealed record CanvasRating(double? Points, CanvasOutcome? Outcome, CanvasCriterion? Criterion);
