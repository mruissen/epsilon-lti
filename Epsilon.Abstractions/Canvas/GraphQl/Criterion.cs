using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record Criterion(
    [property: JsonPropertyName("masteryPoints")] double? MasteryPoints,
    [property: JsonPropertyName("outcome")] Outcome? Outcome
);
