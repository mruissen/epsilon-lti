using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record RubricAssessment(
    [property: JsonPropertyName("assessmentRatings")] IReadOnlyList<AssessmentRating?>? AssessmentRatings
);
