using DocumentFormat.OpenXml.Packaging;
using Epsilon.Abstractions;
using Epsilon.Abstractions.Components;
using Epsilon.Abstractions.Services;
using Epsilon.Components;
using Epsilon.Services;
using Epsilon.UnitTest.Api.Support;
using Moq;

namespace Epsilon.UnitTest.Services;

public class SupplementDocumentServiceTests
{
    private readonly Mock<ILearningDomainService> _domainService = new Mock<ILearningDomainService>();
    private readonly Mock<ILearningOutcomeCanvasResultService> _results = new Mock<ILearningOutcomeCanvasResultService>();
    private readonly SupplementDocumentService _service;

    public SupplementDocumentServiceTests()
    {
        _service = new SupplementDocumentService(_domainService.Object, _results.Object);
    }

    [Fact]
    public async Task GetDocument_ReturnsTheComponentsInOrder()
    {
        // Arrange
        var (domains, outcomes) = TestData.CreateLearningDomains();
        _domainService.Setup(static s => s.GetDomainsFromTenant()).Returns(domains);
        _domainService.Setup(static s => s.GetOutcomes()).ReturnsAsync(outcomes);
        _results.Setup(static s => s.GetSubmissions("101", null)).Returns(AsyncEnumerable.Empty<LearningDomainSubmission>());

        // Act
        var components = await (await _service.GetDocument("101", [TestData.TwoAxisDomain,])).Components.ToListAsync();

        // Assert
        Assert.Equal(
            new[] { typeof(TitleComponent), typeof(DiplomaSupplementCompetenceProfileComponent), typeof(TitleComponent), typeof(KpiListComponent), },
            components.Select(static c => c.GetType()));
        _results.Verify(static s => s.GetSubmissions("101", null), Times.Once);
    }

    [Fact]
    public async Task WriteDocument_WritesEveryComponentToTheStream()
    {
        // Arrange
        var components = new IWordCompetenceComponent[] { new TitleComponent("First"), new TitleComponent("Second"), };
        using var stream = new MemoryStream();

        // Act
        using (await _service.WriteDocument(stream, new SupplementDocument(components.ToAsyncEnumerable())))
        {
        }

        // Assert
        using var document = WordprocessingDocument.Open(stream, false);
        Assert.Equal("First Second ", document.MainDocumentPart!.Document!.Body!.InnerText);
    }
}
