using System.Net;
using System.Net.Http.Json;
using CsvHelper;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Epsilon.UnitTest.Api.Support;

namespace Epsilon.UnitTest.Api;

public class DocumentApiTests : ApiTest
{
    private const string WordContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const string CsvUrl = "/api/document/download/edubadge/csv?from=2024-01-01&to=2024-12-31";

    public DocumentApiTests()
    {
        Api.Canvas.Submissions["101"] = new[]
        {
            TestData.SubmissionEnrollment(1,
                TestData.Submission("before", "2023-05-01T12:00:00Z", (TestData.DesignOutcome, 3)),
                TestData.Submission("during", "2024-05-01T12:00:00Z", (TestData.AnalysisOutcome, 4)),
                TestData.Submission("after", "2025-05-01T12:00:00Z", (TestData.SkillOutcome, 5))),
        };
        Api.Canvas.Submissions["102"] = new[]
        {
            TestData.SubmissionEnrollment(1, TestData.Submission("failed", "2024-05-01T12:00:00Z", (TestData.AnalysisOutcome, 2))),
        };
    }

    [Fact]
    public async Task Word_ReturnsValidDocumentForThePeriod()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        var response = await client.GetAsync("/api/document/download/word?userId=101&from=2024-01-01&to=2024-12-31&domains=hbo-i-2018,pd-2020-bsc");

        using var document = await ReadWord(response, "CompetenceDocument.docx");
        Assert.Equal(new[] { "Starting profile", "Intended development", "Final development", "KPI Table", "KPI Matrix", }, Titles(document));

        // Two domains in three profiles, followed by the KPI table, the legend and the KPI matrix.
        var tables = Tables(document);
        Assert.Equal(9, tables.Count);

        // The starting profile has the submission from before the period, the final profile has all submissions.
        Assert.Equal(new[] { " ", "Software", "Analysis & Advice", "0", "Design", "1", }, Cells(tables[0]));
        Assert.Equal(new[] { "Personal leadership", "0", }, Cells(tables[1]));
        Assert.Equal(new[] { " ", "Software", "Analysis & Advice", "0", "Design", "0", }, Cells(tables[2]));
        Assert.Equal(new[] { "Personal leadership", "0", }, Cells(tables[3]));
        Assert.Equal(new[] { " ", "Software", "Analysis & Advice", "1", "Design", "1", }, Cells(tables[4]));
        Assert.Equal(new[] { "Personal leadership", "1", }, Cells(tables[5]));

        // The KPI table and matrix only have the submission from the period itself.
        Assert.Equal(new[] { "KPI", "Assignments", "Grades", "Analyse requirements", "during", "4", }, Cells(tables[6]));
        Assert.Equal(new[] { " ", "during", "Analyse requirements", "L2", }, Cells(tables[8]));
        Assert.Equal("https://canvas.test/assignments/during", Assert.Single(document.MainDocumentPart!.HyperlinkRelationships).Uri.ToString());
    }

    [Fact]
    public async Task Word_ColorsTheMatrixByGrade()
    {
        Api.Canvas.Submissions["101"] = new[]
        {
            TestData.SubmissionEnrollment(1,
                TestData.Submission("mastered", "2024-05-01T12:00:00Z", (TestData.AnalysisOutcome, 3)),
                TestData.Submission("insufficient", "2024-05-02T12:00:00Z", (TestData.AnalysisOutcome, 2)),
                TestData.Submission("ungraded", "2024-05-03T12:00:00Z", (TestData.AnalysisOutcome, null)),
                TestData.Submission("unrelated", "2024-05-04T12:00:00Z", (TestData.DesignOutcome, 3))),
        };
        using var client = Api.CreateClientFor(TestData.Alice);

        var response = await client.GetAsync("/api/document/download/word?userId=101&from=2024-01-01&to=2024-12-31&domains=hbo-i-2018");

        using var document = await ReadWord(response, "CompetenceDocument.docx");
        var tables = Tables(document);
        var legend = tables[^2].Elements<TableRow>().Take(3).ToDictionary(static r => r.InnerText, static r => Colors(r).First());
        var analysis = tables[^1].Elements<TableRow>().Single(static r => r.InnerText.StartsWith("Analyse requirements", StringComparison.Ordinal));
        Assert.Equal(new[] { legend["Mastered"], legend["NotMastered"], legend["NotAssessed"], "FFFFFF", }, Colors(analysis));
        Assert.Equal(4, Colors(analysis).Distinct().Count());
    }

    [Fact]
    public async Task Word_ContainsOnlyTheRequestedDomains()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        var response = await client.GetAsync("/api/document/download/word?userId=101&from=2024-01-01&to=2024-12-31&domains=pd-2020-bsc");

        using var document = await ReadWord(response, "CompetenceDocument.docx");
        var tables = Tables(document);
        Assert.Equal(6, tables.Count);
        Assert.All(tables.Take(3), static t => Assert.Equal("Personal leadership", Cells(t).First()));
    }

    [Fact]
    public async Task Word_WithoutSubmissionsInPeriod_ReturnsValidDocument()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        var response = await client.GetAsync("/api/document/download/word?userId=101&from=2020-01-01&to=2020-12-31&domains=hbo-i-2018");

        using var document = await ReadWord(response, "CompetenceDocument.docx");
        Assert.Equal(new[] { " ", }, Cells(Tables(document)[^1]));
    }

    [Fact]
    public async Task Supplement_ReturnsValidDocument()
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        var response = await client.GetAsync("/api/document/download/supplement?userId=101&domains=hbo-i-2018,pd-2020-bsc");

        using var document = await ReadWord(response, "SupplementDocument.docx");
        Assert.Equal(new[] { "Applying Knowledge and Understanding", "Performance indicators", }, Titles(document));

        // Only a domain with two axes gets a profile. Outcomes on the lowest level, such as the one for design, are left out.
        var tables = Tables(document);
        Assert.Equal(2, tables.Count);
        Assert.Equal(new[] { " ", "S", "A", "2", "D", "", }, Cells(tables[0]));
        Assert.Equal(
            new[] { "Outcome", "Description", "Analyse requirements", "Analyse requirements description", "Lead yourself", "Lead yourself description", },
            Cells(tables[1]));
    }

    [Theory]
    [InlineData("word?from=2024-01-01&to=2024-12-31&domains=hbo-i-2018")]
    [InlineData("word?userId=101&from=2024-01-01&to=2024-12-31")]
    [InlineData("word?userId=101&from=yesterday&to=2024-12-31&domains=hbo-i-2018")]
    [InlineData("supplement?domains=hbo-i-2018")]
    [InlineData("supplement?userId=101")]
    public async Task Documents_WithInvalidParameters_ReturnBadRequest(string request)
    {
        using var client = Api.CreateClientFor(TestData.Alice);

        await AssertStatus(HttpStatusCode.BadRequest, await client.GetAsync($"/api/document/download/{request}"));
    }

    [Fact]
    public async Task EdubadgeCsv_ContainsStudentsWithSufficientGrades()
    {
        using var client = Api.CreateClientFor(TestData.Teacher);

        var response = await client.PostAsJsonAsync(CsvUrl, new[] { TestData.Alice.Id, TestData.Bob.Id, });

        await AssertStatus(HttpStatusCode.OK, response);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Edubadges.csv", response.Content.Headers.ContentDisposition?.FileName);

        // Bob has no grade of 3 or higher.
        var record = Assert.Single(ReadCsv(await response.Content.ReadAsStringAsync()));
        Assert.Equal(TestData.Alice.LoginId, record["Email"]);
        Assert.Equal(TestData.Alice.LoginId, record["Eppn"]);
        Assert.Equal(
            "<table><tr><td></td><th>Software</th></tr>"
            + "<tr><th>Analysis   Advice</th><td>1</td></tr>"
            + "<tr><th>Design</th><td>1</td></tr></table>",
            record["Narrative"]);

        // The API leaves out submissions after the period. Those from before it are left to Canvas, which the fake doesn't filter.
        Assert.Equal("https://canvas.test/assignments/before https://canvas.test/assignments/during ", record["EvidenceDescription"]);
        Assert.Contains(Api.Canvas.Requests, static r => r.Body.Contains("\"submittedSince\":\"2024-01-01\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EdubadgeCsv_WithoutStudents_ContainsOnlyTheHeader()
    {
        using var client = Api.CreateClientFor(TestData.Teacher);

        var response = await client.PostAsJsonAsync(CsvUrl, Array.Empty<int>());

        await AssertStatus(HttpStatusCode.OK, response);
        Assert.Equal("Email;Eppn;Narrative;EvidenceUrl;EvidenceName;EvidenceDescription;Grade", (await response.Content.ReadAsStringAsync()).Trim());
    }

    [Fact]
    public async Task EdubadgeCsv_WithoutBody_ReturnsBadRequest()
    {
        using var client = Api.CreateClientFor(TestData.Teacher);
        using var content = JsonContent.Create<int[]?>(null);

        await AssertStatus(HttpStatusCode.BadRequest, await client.PostAsync(CsvUrl, content));
    }

    private static async Task<WordprocessingDocument> ReadWord(HttpResponseMessage response, string fileName)
    {
        await AssertStatus(HttpStatusCode.OK, response);
        Assert.Equal(WordContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(fileName, response.Content.Headers.ContentDisposition?.FileName);

        var document = WordprocessingDocument.Open(new MemoryStream(await response.Content.ReadAsByteArrayAsync()), false);
        Assert.Empty(new OpenXmlValidator().Validate(document).Select(static e => $"{e.Path?.XPath}: {e.Description}"));

        return document;
    }

    private static IEnumerable<string> Titles(WordprocessingDocument document)
    {
        return document.MainDocumentPart!.Document!.Body!.Elements<Paragraph>()
                       .Select(static p => p.InnerText)
                       .Where(static t => !string.IsNullOrWhiteSpace(t));
    }

    private static List<Table> Tables(WordprocessingDocument document)
    {
        return document.MainDocumentPart!.Document!.Body!.Elements<Table>().ToList();
    }

    private static IEnumerable<string> Cells(Table table)
    {
        return table.Descendants<TableCell>().Select(static c => c.InnerText);
    }

    private static IEnumerable<string?> Colors(TableRow row)
    {
        return row.Descendants<Shading>().Select(static s => s.Fill?.Value);
    }

    private static List<Dictionary<string, string>> ReadCsv(string content)
    {
        using var reader = new StringReader(content);
        using var csv = CsvReader.Create(reader, new CsvReaderOptions { Separator = ';', });

        var records = new List<Dictionary<string, string>>();
        while (csv.Read())
        {
            records.Add(csv.Headers.ToArray().ToDictionary(static name => name, name => csv.GetString(name)));
        }

        return records;
    }
}
