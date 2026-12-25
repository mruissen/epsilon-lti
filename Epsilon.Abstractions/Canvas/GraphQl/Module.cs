using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record Module(
    [property: JsonPropertyName("name")] string Name
);
