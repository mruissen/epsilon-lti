using System.Collections.ObjectModel;
using Epsilon.Abstractions;
using Epsilon.Abstractions.Services;
using Epsilon.Services;
using Epsilon.UnitTest.Api.Support;
using Moq;
using Tpcly.Canvas.Abstractions.Rest;

namespace Epsilon.UnitTest.Services;

public class EduBadgeServiceTests
{
    private const string Header = "Email;Eppn;Narrative;EvidenceUrl;EvidenceName;EvidenceDescription;Grade";

    private static readonly DateTime s_from = new DateTime(2024, 1, 1);
    private static readonly DateTime s_to = new DateTime(2024, 12, 31);

    private readonly Mock<ILearningOutcomeCanvasResultService> _results = new Mock<ILearningOutcomeCanvasResultService>();
    private readonly Mock<ILearningDomainService> _domainService = new Mock<ILearningDomainService>();
    private readonly EduBadgeService _service;
    private readonly LearningDomainOutcome _analysis;

    public EduBadgeServiceTests()
    {
        var (domains, outcomes) = TestData.CreateLearningDomains();
        _analysis = outcomes.Single(static o => o.Id == TestData.AnalysisOutcome);
        _domainService.Setup(static s => s.GetDomain(TestData.TwoAxisDomain)).ReturnsAsync(domains.Single(static d => d.Id == TestData.TwoAxisDomain));
        _results.Setup(static s => s.SearchUsers(1, "Alice")).ReturnsAsync(new[] { new User("Alice", 101, "alice@student.test"), });
        _service = new EduBadgeService(_results.Object, _domainService.Object);
    }

    [Fact]
    public async Task GetData_ReturnsAssessedSubmissionsUntilTheEndByLogin()
    {
        // Arrange
        var expected = Submission(3, s_to);
        var withoutCriteria = expected with { Criteria = [], };
        SetupSubmissions(expected, withoutCriteria, Submission(4, s_to.AddDays(1)));

        // Act
        var data = await _service.GetData(new Collection<string> { "Alice", }, s_from, s_to);

        // Assert
        var (login, submissions) = Assert.Single(data);
        Assert.Equal("alice@student.test", login);
        Assert.Same(expected, Assert.Single(submissions));
    }

    [Fact]
    public async Task GetData_WithoutSufficientGrade_LeavesOutTheStudent()
    {
        // Arrange
        SetupSubmissions(Submission(2.9, s_to));

        // Act
        var data = await _service.GetData(new Collection<string> { "Alice", }, s_from, s_to);

        // Assert
        Assert.Empty(data);
    }

    [Fact]
    public async Task WriteDocument_WritesTableAndAssignmentUrls()
    {
        // Arrange
        var data = new Dictionary<string, List<LearningDomainSubmission>>
        {
            ["alice@student.test"] = [Submission(3, s_to), Submission(2, s_to), Submission(4, s_to) with { AssignmentUrl = null, },],
        };

        // Act
        var lines = (await _service.WriteDocument(data)).Split(new[] { '\r', '\n', }, StringSplitOptions.RemoveEmptyEntries);

        // Assert: two of the three grades are sufficient, and two of the three submissions have a url.
        Assert.Equal(2, lines.Length);
        Assert.Equal(Header, lines[0]);
        Assert.StartsWith("alice@student.test;alice@student.test;", lines[1], StringComparison.Ordinal);
        Assert.Contains("<th>Analysis   Advice</th><td>2</td>", lines[1], StringComparison.Ordinal);
        Assert.Contains("<th>Design</th><td>0</td>", lines[1], StringComparison.Ordinal);
        Assert.Contains("https://canvas.test/essay https://canvas.test/essay ", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task WriteDocument_WithoutData_WritesOnlyTheHeader()
    {
        var content = await _service.WriteDocument(new Dictionary<string, List<LearningDomainSubmission>>());

        Assert.Equal(Header, content.Trim());
    }

    private void SetupSubmissions(params LearningDomainSubmission[] submissions)
    {
        _results.Setup(static s => s.GetSubmissions("101", s_from)).Returns(submissions.ToAsyncEnumerable());
    }

    private LearningDomainSubmission Submission(double grade, DateTime submittedAt)
    {
        return new LearningDomainSubmission(
            "essay",
            new Uri("https://canvas.test/essay"),
            submittedAt,
            [new LearningDomainCriteria(_analysis.Id, 3),],
            [new LearningDomainOutcomeRecord(_analysis, grade),]);
    }
}
