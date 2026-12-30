using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.Rest;

public record User(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("login_id")] string LoginId
);
