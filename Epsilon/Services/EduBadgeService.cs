using System.Globalization;
using System.Text;
using CsvHelper;
using Epsilon.Abstractions;
using Epsilon.Abstractions.Services;
using Epsilon.Abstractions.Canvas.Rest;

namespace Epsilon.Services;

public class EduBadgeService : IEduBadgeService
{
    private readonly ILearningOutcomeCanvasResultService _canvasResultService;
    private readonly ILearningDomainService _learningDomainService;

    public EduBadgeService(ILearningOutcomeCanvasResultService canvasResultService, ILearningDomainService learningDomainService)
    {
        _canvasResultService = canvasResultService;
        _learningDomainService = learningDomainService;
    }

    public async Task<Dictionary<string, List<LearningDomainSubmission>>> GetData(IEnumerable<User> students, DateTime from, DateTime to)
    {
        var results = new Dictionary<string, List<LearningDomainSubmission>>();
        foreach (var student in students)
        {
            var result = await _canvasResultService.GetSubmissions(student.Id.ToString(CultureInfo.InvariantCulture), from)
                                                   .Where(e => e.Criteria.Any() && e.SubmittedAt <= to)
                                                   .ToListAsync();

            if (result.Any(static r => r.Results.Any(static rr => rr.Grade >= 3)))
                results.Add(student.LoginId, result);
        }

        return results;
    }

    private async Task<string> GenerateTableDelta(KeyValuePair<string, List<LearningDomainSubmission>> userSubmissions)
    {
        var domainFromResults = await _learningDomainService.GetDomain("hbo-i-2018");
        
        var listResults = new List<LearningDomainOutcomeRecord>();

        foreach (var submission in userSubmissions.Value)
            listResults.AddRange(submission.Results);
        
        var table = "<table><tr><td></td>";
        foreach (var rowTypes in domainFromResults!.ColumnsSet!.Types.OrderBy(static r => r.Order))
            table += $"<th>{rowTypes.Name.Replace('&', ' ')}</th>";

        table += "</tr>";


        foreach (var rowTypes in domainFromResults.RowsSet.Types.OrderBy(static r => r.Order))
        {
            table += $"<tr><th>{rowTypes.Name.Replace('&', ' ')}</th>";
            
            foreach (var columnTypes in domainFromResults!.ColumnsSet.Types.OrderBy(static r => r.Order))
            {
                var count = listResults.Count(r => r.Outcome.Column?.Id == columnTypes.Id && r.Outcome.Row.Id == rowTypes.Id && r.Grade >= 3);
                table += $"<td>{count}</td>";
            }

            table += "</tr>";
        }

        table += "</table>";

        return table;
    }
    
    private static string CollectAssignmentUrls(List<LearningDomainSubmission> submissions)
    {
        var urls = new StringBuilder();
        foreach (var submission in submissions)
        {
            if (submission.AssignmentUrl != null)
                urls.Append(submission.AssignmentUrl).Append(' ');
        }

        return urls.ToString();
    }

    public async Task<string> WriteDocument(Dictionary<string, List<LearningDomainSubmission>> data)
    {
        var collection = new List<EdubadgeRecord>();
        foreach (var userSubmissions in data)
        {
            collection.Add(new EdubadgeRecord()
            {
                Email = userSubmissions.Key,
                Eppn = userSubmissions.Key,
                Narrative = $"{await GenerateTableDelta(userSubmissions)}",
                EvidenceDescription = $"{CollectAssignmentUrls(userSubmissions.Value)}", 
             });
        }

        var options = new CsvWriterOptions
        {
            Separator = ';',
            NewLine = Environment.NewLine,
            Quoting = CsvQuoting.WhenNeededOrWhitespace,
        };
        await using var writer = new StringWriter();
        await using var csv = CsvWriter.Create(writer, options);
        await csv.WriteRecordsAsync(collection);
        await csv.FlushAsync();
        return writer.ToString();
    }
    
}