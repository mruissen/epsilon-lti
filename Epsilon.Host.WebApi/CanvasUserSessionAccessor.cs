using System.Globalization;
using Epsilon.Abstractions;
using Epsilon.Host.WebApi.Lti;
using Epsilon.Host.WebApi.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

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

        var token = await context.GetTokenAsync("access_token");
        if (token == null)
        {
            return null;
        }

        var message = new LtiMessage(token);
        var courseId = message.GetCustom("course_id");
        var userId = message.GetCustom("user_id");
        if (courseId == null || userId == null)
        {
            return null;
        }

        return new CanvasUserSession(
            int.Parse(courseId, CultureInfo.InvariantCulture),
            int.Parse(userId, CultureInfo.InvariantCulture),
            message.Roles.Contains("http://purl.imsglobal.org/vocab/lis/v2/membership#Instructor")
        );
    }
}
