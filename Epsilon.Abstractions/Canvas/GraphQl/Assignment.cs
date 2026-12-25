using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record Assignment(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("modules")] IEnumerable<Module>? Modules,
    [property: JsonPropertyName("rubric")] Rubric? Rubric,
    [property: JsonPropertyName("htmlUrl")] Uri? HtmlUrl
);
