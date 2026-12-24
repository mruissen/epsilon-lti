namespace Epsilon.Host.WebApi.TokenCheck;

/// <summary>
/// Thrown when Canvas rejects the access token, because it is expired, deleted or wrong.
/// </summary>
public class CanvasTokenInactiveException : Exception
{
    public CanvasTokenInactiveException()
    {
    }

    public CanvasTokenInactiveException(string message)
        : base(message)
    {
    }

    public CanvasTokenInactiveException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public static CanvasTokenInactiveException ForHost(string host)
    {
        return new CanvasTokenInactiveException(
            $"""
             {host} rejected the token, so Epsilon can't read anything from Canvas.
             Create a new access token in Canvas, set it as Canvas__AccessToken on the server and recreate the API container.
             Is the token still valid? Then check that Canvas__ApiUrl is the Canvas the token was made in.
             """);
    }
}
