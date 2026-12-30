using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record Enrollment(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("user")] User? User,
    [property: JsonPropertyName("course")] Course? Course
);
