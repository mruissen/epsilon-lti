using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record Outcome(
    [property: JsonPropertyName("_id")] int Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("masteryPoints")] double? MasteryPoints
);
