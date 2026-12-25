using System.Globalization;
using Epsilon.Abstractions;
using Epsilon.Host.WebApi.Options;
using Microsoft.Extensions.Options;
using Tpcly.Lti;

namespace Epsilon.Host.WebApi;

public class CanvasUserSessionAccessor : ICanvasUserSessionAccessor
{
    private readonly IHttpContextAccessor _contextAccessor;
    private readonly CanvasOptions _canvasOptions;
    private readonly IHostEnvironment _environment;

    public CanvasUserSessionAccessor(IHttpContextAccessor contextAccessor, IOptions<CanvasOptions> canvasOptions, IHostEnvironment environment)
    {
        _contextAccessor = contextAccessor;
        _canvasOptions = canvasOptions.Value;
        _environment = environment;
    }

    public async Task<CanvasUserSession?> GetSessionAsync()
    {
        var context = _contextAccessor.HttpContext;
        if (context == null)
        {
            return null;
        }

        // Without an LTI launch there is no user, so in development it can come from the settings.
        if (_environment.IsDevelopment() && _canvasOptions is { OverrideCourseId: { } overrideCourseId, OverrideUserId: { } overrideUserId, })
        {
            return new CanvasUserSession(overrideCourseId, overrideUserId, true);
        }

        var ltiMessage = await context.GetLtiMessageAsync();
        if (ltiMessage?.Custom == null
            || !ltiMessage.Custom.TryGetValue("course_id", out var courseId)
            || !ltiMessage.Custom.TryGetValue("user_id", out var userId))
        {
            return null;
        }

        return new CanvasUserSession(
            int.Parse(courseId.ToString()!, CultureInfo.InvariantCulture),
            int.Parse(userId.ToString()!, CultureInfo.InvariantCulture),
            ltiMessage.Roles?.Contains("http://purl.imsglobal.org/vocab/lis/v2/membership#Instructor") ?? false
        );
    }
}
