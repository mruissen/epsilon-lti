using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record LegacyNode(
    [property: JsonPropertyName("enrollments")] IEnumerable<Enrollment>? Enrollments
    );
