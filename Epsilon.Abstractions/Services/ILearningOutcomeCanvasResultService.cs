namespace Epsilon.Abstractions.Services;

public interface ILearningOutcomeCanvasResultService
{
    IAsyncEnumerable<LearningDomainSubmission> GetSubmissions(string studentId,  DateTime? submittedSince = null);
}