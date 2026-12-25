using System.Text.Json.Serialization;

namespace Epsilon.Abstractions.Canvas.GraphQl;

public record GraphQlConnection<TNode>(
    [property: JsonPropertyName("nodes")] IReadOnlyList<TNode> Nodes
);
