using System.Text.Json.Serialization;

namespace Epsilon.Canvas;

public record GraphQlQuery(
    [property: JsonPropertyName("query")] string Query,
    [property: JsonPropertyName("variables")] IDictionary<string, object>? Variables
);
