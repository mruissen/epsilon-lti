using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record GraphQlQueryResponse(
    [property: JsonPropertyName("data")] GraphQlSchema? Data
);
