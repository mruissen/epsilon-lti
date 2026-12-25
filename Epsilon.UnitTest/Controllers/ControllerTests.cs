using System.Collections.ObjectModel;
using System.Text;
using Epsilon.Abstractions;
using Epsilon.Abstractions.Components;
using Epsilon.Abstractions.Services;
using Epsilon.Host.WebApi.Controllers;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Epsilon.Abstractions.Canvas.GraphQl;
using User = Epsilon.Abstractions.Canvas.Rest.User;

namespace Epsilon.UnitTest.Controllers;

/// <summary>
/// Tests every controller action on its own, with mocked services.
/// </summary>
public class ControllerTests
{
    private const string WordContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static readonly DateTime s_from = new DateTime(2024, 1, 1);
    private static readonly DateTime s_to = new DateTime(2024, 12, 31);

    private readonly Mock<ICompetenceDocumentService> _competenceDocuments = new Mock<ICompetenceDocumentService>(MockBehavior.Strict);
    private readonly Mock<ISupplementDocumentService> _supplementDocuments = new Mock<ISupplementDocumentService>(MockBehavior.Strict);
    private readonly Mock<IEduBadgeService> _eduBadges = new Mock<IEduBadgeService>(MockBehavior.Strict);
    private readonly Mock<IFilterService> _filters = new Mock<IFilterService>(MockBehavior.Strict);
    private readonly Mock<ILearningDomainService> _domains = new Mock<ILearningDomainService>(MockBehavior.Strict);
    private readonly Mock<ILearningOutcomeCanvasResultService> _results = new Mock<ILearningOutcomeCanvasResultService>(MockBehavior.Strict);
    private readonly Mock<IAuthorizationUser> _authorization = new Mock<IAuthorizationUser>(MockBehavior.Strict);

    private DocumentController Documents => new DocumentController(_competenceDocuments.Object, _eduBadges.Object, _supplementDocuments.Object, _authorization.Object, _filters.Object);

    private FilterController Filters => new FilterController(_filters.Object, _authorization.Object);

    private LearningController Learning => new LearningController(_domains.Object, _results.Object, _authorization.Object);

    [Fact]
    public async Task DownloadWord_ReturnsTheWrittenDocument()
    {
        _authorization.Setup(static a => a.HasCurrentUserAccessToUser("101")).ReturnsAsync(true);
        var document = new CompetenceDocument(AsyncEnumerable.Empty<IWordCompetenceComponent>());
        _competenceDocuments.Setup(static s => s.GetDocument("101", s_from, s_to, new[] { "one", "two", })).ReturnsAsync(document);
        _competenceDocuments.Setup(s => s.WriteDocument(It.IsAny<Stream>(), document))
                            .Callback(static (Stream stream, CompetenceDocument _) => stream.Write("word"u8))
                            .ReturnsAsync(() => null!);

        var result = await Documents.DownloadWord("101", s_from, s_to, "one,two");

        AssertFile(result, "word", WordContentType, "CompetenceDocument.docx");
    }

    [Fact]
    public async Task DownloadSupplement_ReturnsTheWrittenDocument()
    {
        _authorization.Setup(static a => a.HasCurrentUserAccessToUser("101")).ReturnsAsync(true);
        var document = new SupplementDocument(AsyncEnumerable.Empty<IWordCompetenceComponent>());
        _supplementDocuments.Setup(static s => s.GetDocument("101", new[] { "one", "two", })).ReturnsAsync(document);
        _supplementDocuments.Setup(s => s.WriteDocument(It.IsAny<Stream>(), document))
                            .Callback(static (Stream stream, SupplementDocument _) => stream.Write("supplement"u8))
                            .ReturnsAsync(() => null!);

        var result = await Documents.DownloadSupplement("101", "one,two");

        AssertFile(result, "supplement", WordContentType, "SupplementDocument.docx");
    }

    [Fact]
    public async Task DownloadCsv_ReturnsTheWrittenCsv()
    {
        _authorization.Setup(static a => a.IsCurrentUserTeacher()).ReturnsAsync(true);
        var alice = new User("Alice", 101, "alice@student.test");
        _filters.Setup(static s => s.GetAccessibleStudents()).ReturnsAsync([alice, new User("Bob", 102, "bob@student.test"),]);
        var data = new Dictionary<string, List<LearningDomainSubmission>>();
        _eduBadges.Setup(s => s.GetData(new[] { alice, }, s_from, s_to)).ReturnsAsync(data);
        _eduBadges.Setup(s => s.WriteDocument(data)).ReturnsAsync("é;csv");

        var result = await Documents.DownloadCsv(new Collection<int> { 101, }, s_from, s_to);

        AssertFile(result, "é;csv", "text/csv", "Edubadges.csv");
    }

    [Fact]
    public async Task GetParticipatedTerms_ReturnsTheTermsOfTheStudent()
    {
        var terms = new[] { new EnrollmentTerm("Spring", "1", s_from, s_to), };
        _authorization.Setup(static a => a.HasCurrentUserAccessToUser("101")).ReturnsAsync(true);
        _filters.Setup(static s => s.GetParticipatedTerms("101")).ReturnsAsync(terms);
        using var controller = Filters;

        var result = await controller.GetParticipatedTerms("101");

        Assert.Same(terms, Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    [Fact]
    public async Task GetAccessibleStudents_ReturnsTheStudents()
    {
        var students = new[] { new User("Alice", 101, "alice@student.test"), };
        _filters.Setup(static s => s.GetAccessibleStudents()).ReturnsAsync(students);
        using var controller = Filters;

        Assert.Same(students, await controller.GetAccessibleStudents());
    }

    [Fact]
    public async Task GetResults_WithAccess_ReturnsTheSubmissions()
    {
        var submission = new LearningDomainSubmission("essay", null, s_from, [], []);
        _authorization.Setup(static a => a.HasCurrentUserAccessToUser("101")).ReturnsAsync(true);
        _results.Setup(static s => s.GetSubmissions("101", null)).Returns(new[] { submission, }.ToAsyncEnumerable());

        var result = await Learning.GetResults("101");

        var submissions = Assert.IsAssignableFrom<IEnumerable<LearningDomainSubmission>>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Same(submission, Assert.Single(submissions));
    }

    [Fact]
    public async Task GetResults_WithoutAccess_ReturnsForbidAndReadsNothing()
    {
        _authorization.Setup(static a => a.HasCurrentUserAccessToUser("102")).ReturnsAsync(false);

        var result = await Learning.GetResults("102");

        Assert.IsType<ForbidResult>(result.Result);
        _results.VerifyNoOtherCalls();
    }

    /// <summary>The services are strict mocks, so these also fail when anything is read.</summary>
    [Fact]
    public async Task StudentData_WithoutAccess_ReturnsForbidAndReadsNothing()
    {
        _authorization.Setup(static a => a.HasCurrentUserAccessToUser("102")).ReturnsAsync(false);
        _authorization.Setup(static a => a.IsCurrentUserTeacher()).ReturnsAsync(false);
        using var filters = Filters;

        Assert.IsType<ForbidResult>(await Documents.DownloadWord("102", s_from, s_to, "one"));
        Assert.IsType<ForbidResult>(await Documents.DownloadSupplement("102", "one"));
        Assert.IsType<ForbidResult>(await Documents.DownloadCsv(new Collection<int> { 102, }, s_from, s_to));
        Assert.IsType<ForbidResult>((await filters.GetParticipatedTerms("102")).Result);
    }

    [Fact]
    public async Task GetDomain_ReturnsTheDomain()
    {
        var domain = new LearningDomain { Id = "one", };
        _domains.Setup(static s => s.GetDomain("one")).ReturnsAsync(domain);

        var result = await Learning.GetDomain("one");

        Assert.Same(domain, Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    [Fact]
    public async Task GetDomain_ThatDoesNotExist_ReturnsNotFound()
    {
        _domains.Setup(static s => s.GetDomain("unknown")).ReturnsAsync(() => null);

        var result = await Learning.GetDomain("unknown");

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task GetDomainOutcomes_ReturnsTheOutcomes()
    {
        var outcomes = new[] { new LearningDomainOutcome { Id = 1, }, };
        _domains.Setup(static s => s.GetOutcomes()).ReturnsAsync(outcomes);

        var result = await Learning.GetDomainOutcomes();

        Assert.Same(outcomes, Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    private static void AssertFile(IActionResult result, string content, string contentType, string name)
    {
        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal(content, Encoding.UTF8.GetString(file.FileContents));
        Assert.Equal(contentType, file.ContentType);
        Assert.Equal(name, file.FileDownloadName);
    }
}
