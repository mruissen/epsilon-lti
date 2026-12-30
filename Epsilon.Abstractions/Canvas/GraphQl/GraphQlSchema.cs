using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record GraphQlSchema(
    [property: JsonPropertyName("allCourses")] IEnumerable<Course>? Courses,
    [property: JsonPropertyName("course")] Course? Course,
    [property: JsonPropertyName("legacyNode")] LegacyNode? LegacyNode
);
