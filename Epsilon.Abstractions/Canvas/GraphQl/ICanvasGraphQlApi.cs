namespace Epsilon.Abstractions.Canvas.GraphQl;

public interface ICanvasGraphQlApi
{
    Task<GraphQlSchema?> Query(string query, IDictionary<string, object>? variables = null);
}
