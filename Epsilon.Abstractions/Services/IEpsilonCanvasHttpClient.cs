namespace Epsilon.Abstractions.Services;

public interface IEpsilonCanvasHttpClient
{

    Task<HttpResponseMessage> Request(HttpMethod method, string path, HttpContent? body = null);
}