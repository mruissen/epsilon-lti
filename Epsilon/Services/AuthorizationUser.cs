using System.Globalization;
using Epsilon.Abstractions;
using Epsilon.Abstractions.Services;

namespace Epsilon.Services;

public class AuthorizationUser : IAuthorizationUser
{
    private readonly IFilterService _filterService;
    private readonly ICanvasUserSessionAccessor _sessionAccessor;

    public AuthorizationUser(ICanvasUserSessionAccessor sessionAccessor, IFilterService filterService)
    {
        _filterService = filterService;
        _sessionAccessor = sessionAccessor;
    }


    public async Task<bool> HasCurrentUserAccessToUser(string userId)
    {
        var canvasUser = await _sessionAccessor.GetSessionAsync();
        if (canvasUser == null)
        {
            return false;
        }

        if (userId == canvasUser.UserId.ToString(CultureInfo.InvariantCulture))
        {
            return true;
        }

        var accessibleStudents = await _filterService.GetAccessibleStudents();
        return accessibleStudents.Any(u => u.Id.ToString(CultureInfo.InvariantCulture) == userId);
    }

    public async Task<bool> IsCurrentUserTeacher()
    {
        var canvasUser = await _sessionAccessor.GetSessionAsync();

        return canvasUser?.IsTeacher ?? false;
    }
}