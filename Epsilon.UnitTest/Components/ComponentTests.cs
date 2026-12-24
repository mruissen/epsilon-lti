using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Epsilon.Abstractions;
using Epsilon.Abstractions.Components;
using Epsilon.Components;
using Epsilon.UnitTest.Api.Support;

namespace Epsilon.UnitTest.Components;

/// <summary>
/// Tests every Word component on its own, by writing it to an empty document.
/// </summary>
public sealed class ComponentTests : IDisposable
{
    private readonly WordprocessingDocument _document = WordprocessingDocument.Create(new MemoryStream(), WordprocessingDocumentType.Document);
    private readonly LearningDomain[] _domains;
    private readonly LearningDomainOutcome[] _outcomes;
    private readonly LearningDomain[] _twoAxisDomain;
    private readonly LearningDomain[] _oneAxisDomain;

    public ComponentTests()
    {
        _document.AddMainDocumentPart().Document = new Document(new Body());
        (_domains, _outcomes) = TestData.CreateLearningDomains();
        _twoAxisDomain = _domains.Where(static d => d.Id == TestData.TwoAxisDomain).ToArray();
        _oneAxisDomain = _domains.Where(static d => d.Id == TestData.OneAxisDomain).ToArray();
    }

    private LearningDomainOutcome Analysis => _outcomes.Single(static o => o.Id == TestData.AnalysisOutcome);

    private LearningDomainOutcome Skill => _outcomes.Single(static o => o.Id == TestData.SkillOutcome);

    [Fact]
    public async Task Title_WritesTextFollowedByWhiteSpace()
    {
        var body = await Write(new TitleComponent("Hello"));

        Assert.Equal(new[] { "Hello", " ", }, body.Elements<Paragraph>().Select(static p => p.InnerText));
    }

    [Fact]
    public async Task CompetenceProfile_WithTwoAxes_CountsOutcomesByRowAndColumn()
    {
        var submissions = new[] { Submission("one", (Analysis, 4, 3)), Submission("two", (Analysis, 4, 3)), };

        var body = await Write(new CompetenceProfileComponent(submissions, _twoAxisDomain, _outcomes));

        var table = Assert.Single(body.Elements<Table>());
        Assert.Equal(new[] { " ", "Software", "Analysis & Advice", "2", "Design", "0", }, Cells(table));
        Assert.Equal(new[] { "A8D08D", "FFFFFF", }, Colors(table));
    }

    [Fact]
    public async Task CompetenceProfile_WithOneAxis_CountsOutcomesByRow()
    {
        var body = await Write(new CompetenceProfileComponent(new[] { Submission("one", (Skill, 4, 3)), }, _oneAxisDomain, _outcomes));

        var table = Assert.Single(body.Elements<Table>());
        Assert.Equal(new[] { "Personal leadership", "1", }, Cells(table));
        Assert.Equal(new[] { "A8D08D", }, Colors(table));
    }

    [Fact]
    public async Task DiplomaSupplementCompetenceProfile_WritesLevelsOfDomainsWithTwoAxes()
    {
        var submissions = new[] { Submission("one", (Analysis, 4, 3), (Skill, 4, 3)), };

        var body = await Write(new DiplomaSupplementCompetenceProfileComponent(submissions, _domains, _outcomes));

        var table = Assert.Single(body.Elements<Table>());
        Assert.Equal(new[] { " ", "S", "A", "2", "D", "", }, Cells(table));
    }

    [Fact]
    public async Task DiplomaSupplementCompetenceProfile_IgnoresOutcomesThatAreNotGiven()
    {
        var submissions = new[] { Submission("one", (Analysis, 4, 3)), };

        var body = await Write(new DiplomaSupplementCompetenceProfileComponent(submissions, _twoAxisDomain, new[] { Skill, }));

        Assert.Equal(new[] { " ", "S", "A", "", "D", "", }, Cells(Assert.Single(body.Elements<Table>())));
    }

    [Fact]
    public async Task KpiList_WritesEveryKnownOutcomeOnce()
    {
        var submissions = new[] { Submission("one", (Skill, 4, 3), (Analysis, 4, 3)), Submission("two", (Analysis, 2, 3)), };

        var body = await Write(new KpiListComponent(submissions, _domains, new[] { Analysis, }));

        Assert.Equal(
            new[] { "Outcome", "Description", "Analyse requirements", "Analyse requirements description", },
            Cells(Assert.Single(body.Elements<Table>())));
    }

    [Fact]
    public async Task KpiTable_WritesAssignmentsAndGradesByOutcome()
    {
        var submissions = new[] { Submission("one", (Analysis, 4, 3)), Submission("two", (Analysis, 2.5, 3), (Skill, 5, 3)), };

        var body = await Write(new KpiTableComponent(submissions, _domains, _outcomes));

        Assert.Equal(
            new[] { "KPI", "Assignments", "Grades", "Analyse requirements", "onetwo", "42.5", "Lead yourself", "two", "5", },
            Cells(Assert.Single(body.Elements<Table>())));
        Assert.Equal(
            new[] { "https://canvas.test/one", "https://canvas.test/two", "https://canvas.test/two", },
            _document.MainDocumentPart!.HyperlinkRelationships.Select(static r => r.Uri.ToString()).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task KpiMatrix_StartsWithLegend()
    {
        var body = await Write(new KpiMatrixComponent(new[] { Submission("one", (Analysis, 4, 3)), }, _domains, _outcomes));

        Assert.Equal(
            new[] { "", "Mastered", "", "NotMastered", "", "NotAssessed", "1/2/3/4/5", "Grade", },
            Cells(body.Elements<Table>().First()));
    }

    [Theory]
    [InlineData(4.0, 3.0, "44F656")]
    [InlineData(3.0, 3.0, "44F656")]
    [InlineData(2.0, 3.0, "FA1818")]
    [InlineData(null, 3.0, "9F2B68")]
    [InlineData(4.0, null, "FFFFFF")]
    public async Task KpiMatrix_ColorsOutcomeByGradeAndMasteryPoints(double? grade, double? masteryPoints, string color)
    {
        var body = await Write(new KpiMatrixComponent(new[] { Submission("one", (Analysis, grade, masteryPoints)), }, _domains, _outcomes));

        var rows = body.Elements<Table>().Last().Elements<TableRow>().ToList();
        Assert.Equal(new[] { " ", "one", }, Cells(rows[0]));
        Assert.Equal(new[] { "Analyse requirements", "L2", }, Cells(rows[1]));
        Assert.Equal(new[] { color, }, Colors(rows[1]));
    }

    [Fact]
    public void CreateText_WritesParagraph()
    {
        var paragraph = Helpers.Text("text");

        Assert.Equal("text", paragraph.InnerText);
        Assert.Null(paragraph.ParagraphProperties);
    }

    [Fact]
    public void CreateCenteredText_WritesCenteredParagraph()
    {
        var paragraph = Helpers.CenteredText("text");

        Assert.Equal("text", paragraph.InnerText);
        Assert.Equal(JustificationValues.Center, paragraph.ParagraphProperties?.Justification?.Val?.Value);
    }

    [Fact]
    public void CreateWhiteSpace_WritesSpace()
    {
        Assert.Equal(" ", Helpers.WhiteSpace().InnerText);
    }

    [Fact]
    public void CreateTable_HasBordersAndNoRows()
    {
        var table = Helpers.Table();

        Assert.Equal(6, table.GetFirstChild<TableProperties>()?.TableBorders?.Elements<BorderType>().Count(static b => b.Val?.Value == BorderValues.Single));
        Assert.Single(table.Elements<TableGrid>());
        Assert.Empty(table.Elements<TableRow>());
    }

    [Fact]
    public void CreateTableCell_SetsWidthAndContent()
    {
        var cell = Helpers.Cell("700", new Paragraph(), new Paragraph());

        Assert.Equal("700", cell.TableCellProperties?.TableCellWidth?.Width?.Value);
        Assert.Null(cell.TableCellProperties?.Shading);
        Assert.Equal(2, cell.Elements<Paragraph>().Count());
    }

    [Fact]
    public void CreateTableCell_WithShading_CopiesTheShading()
    {
        var shading = new Shading { Fill = "123456", };

        var cell = Helpers.ShadedCell("700", shading, new Paragraph());

        Assert.Equal("700", cell.TableCellProperties?.TableCellWidth?.Width?.Value);
        Assert.Equal("123456", cell.TableCellProperties?.Shading?.Fill?.Value);
        Assert.NotSame(shading, cell.TableCellProperties?.Shading);
        Assert.Single(cell.Elements<Paragraph>());
    }

    public void Dispose()
    {
        _document.Dispose();
    }

    private async Task<Body> Write(IWordCompetenceComponent component)
    {
        var body = await component.AddToWordDocument(_document.MainDocumentPart!);

        Assert.Same(_document.MainDocumentPart!.Document!.Body, body);
        return body!;
    }

    private static LearningDomainSubmission Submission(string name, params (LearningDomainOutcome Outcome, double? Grade, double? MasteryPoints)[] results)
    {
        return new LearningDomainSubmission(
            name,
            new Uri($"https://canvas.test/{name}"),
            new DateTime(2024, 5, 1),
            results.Select(static r => new LearningDomainCriteria(r.Outcome.Id, r.MasteryPoints)).ToList(),
            results.Select(static r => new LearningDomainOutcomeRecord(r.Outcome, r.Grade)).ToList());
    }

    private static IEnumerable<string> Cells(OpenXmlElement element)
    {
        return element.Descendants<TableCell>().Select(static c => c.InnerText);
    }

    private static IEnumerable<string?> Colors(OpenXmlElement element)
    {
        return element.Descendants<Shading>().Select(static s => s.Fill?.Value);
    }

    /// <summary>Gives access to the protected helpers of the base class.</summary>
    private sealed class Helpers : AbstractCompetenceComponent
    {
        private Helpers()
            : base([], [], [])
        {
        }

        public static Paragraph Text(string text) => CreateText(text);

        public static Paragraph CenteredText(string text) => CreateCenteredText(text);

        public static Paragraph WhiteSpace() => CreateWhiteSpace();

        public static Table Table() => CreateTable();

        public static TableCell Cell(string width, params OpenXmlElement[] elements) => CreateTableCell(width, elements);

        public static TableCell ShadedCell(string width, Shading shading, params OpenXmlElement[] elements) => CreateTableCell(width, shading, elements);

        public override Task<Body?> AddToWordDocument(MainDocumentPart mainDocumentPart) => throw new NotSupportedException();
    }
}
