using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record Criteria(
    [property: JsonPropertyName("outcome")] Outcome? Outcome
);
