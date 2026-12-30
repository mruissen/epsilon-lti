using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record Rubric(
    [property: JsonPropertyName("criteria")] IEnumerable<Criteria>? Criteria
);
