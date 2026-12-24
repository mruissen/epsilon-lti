namespace Epsilon.Abstractions;

public interface ICanvasUserSessionAccessor
{
    Task<CanvasUserSession?> GetSessionAsync();
}