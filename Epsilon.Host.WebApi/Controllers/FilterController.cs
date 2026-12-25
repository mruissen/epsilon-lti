using Epsilon.Abstractions.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Epsilon.Abstractions.Canvas.GraphQl;
using User = Epsilon.Abstractions.Canvas.Rest.User;

namespace Epsilon.Host.WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class FilterController : Controller
{
    private readonly IFilterService _filterService;
    private readonly IAuthorizationUser _authorizationUser;

    public FilterController(IFilterService filterService, IAuthorizationUser authorizationUser)
    {
        _filterService = filterService;
        _authorizationUser = authorizationUser;
    }

    [HttpGet("participated-terms")]
    public async Task<ActionResult<IEnumerable<EnrollmentTerm>>> GetParticipatedTerms(string studentId)
    {
        if (!await _authorizationUser.HasCurrentUserAccessToUser(studentId))
        {
            return Forbid();
        }

        return Ok(await _filterService.GetParticipatedTerms(studentId));
    }

    [HttpGet("accessible-students")]
    public async Task<IEnumerable<User>> GetAccessibleStudents()
    {
        return await _filterService.GetAccessibleStudents();
    }
}