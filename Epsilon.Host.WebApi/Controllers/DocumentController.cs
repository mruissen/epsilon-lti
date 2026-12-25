using System.Collections.ObjectModel;
using System.Text;
using Epsilon.Abstractions.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Epsilon.Host.WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class DocumentController : ControllerBase
{
    private readonly ICompetenceDocumentService _competenceDocumentService;
    private readonly ISupplementDocumentService _supplementDocumentService;
    private readonly IEduBadgeService _eduBadgeService;
    private readonly IAuthorizationUser _authorizationUser;
    private readonly IFilterService _filterService;

    public DocumentController(
        ICompetenceDocumentService competenceDocumentService,
        IEduBadgeService eduBadgeService,
        ISupplementDocumentService supplementDocumentService,
        IAuthorizationUser authorizationUser,
        IFilterService filterService
    )
    {
        _competenceDocumentService = competenceDocumentService;
        _eduBadgeService = eduBadgeService;
        _supplementDocumentService = supplementDocumentService;
        _authorizationUser = authorizationUser;
        _filterService = filterService;
    }


    [HttpGet("download/word")]
    public async Task<IActionResult> DownloadWord(string userId, DateTime from, DateTime to, string domains)
    {
        if (!await _authorizationUser.HasCurrentUserAccessToUser(userId))
        {
            return Forbid();
        }

        var document = _competenceDocumentService.GetDocument(userId, from, to, domains.Split(','));

        using var stream = new MemoryStream();
        await _competenceDocumentService.WriteDocument(stream, await document);

        return File(
            stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            "CompetenceDocument.docx"
        );
    }
    
    [HttpGet("download/supplement")]
    public async Task<IActionResult> DownloadSupplement(string userId, string domains)
    {
        if (!await _authorizationUser.HasCurrentUserAccessToUser(userId))
        {
            return Forbid();
        }

        var document = _supplementDocumentService.GetDocument(userId, domains.Split(','));

        using var stream = new MemoryStream();
        await _supplementDocumentService.WriteDocument(stream, await document);

        return File(
            stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            "SupplementDocument.docx"
        );
    }
    
    
    [HttpPost("download/edubadge/csv")]
    public async Task<IActionResult> DownloadCsv(Collection<int> studentIds, DateTime from, DateTime to)
    {
        if (!await _authorizationUser.IsCurrentUserTeacher())
        {
            return Forbid();
        }

        var requestedIds = studentIds.ToHashSet();
        var students = (await _filterService.GetAccessibleStudents()).Where(s => requestedIds.Contains(s.Id)).ToList();
        if (students.Count != requestedIds.Count)
        {
            return Forbid();
        }

        var data = await _eduBadgeService.GetData(students, from, to);
        var contents  = await _eduBadgeService.WriteDocument(data);
        
        var byteArray = Encoding.UTF8.GetBytes(contents);
        var stream = new MemoryStream(byteArray);
        
        return File(
            stream.ToArray(),
            "text/csv",
            "Edubadges.csv"
        );
    }
}