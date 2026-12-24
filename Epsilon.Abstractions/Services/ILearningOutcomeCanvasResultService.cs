using User = Tpcly.Canvas.Abstractions.Rest.User;
namespace Epsilon.Abstractions.Services;

public interface ILearningOutcomeCanvasResultService
{
    IAsyncEnumerable<LearningDomainSubmission> GetSubmissions(string studentId,  DateTime? submittedSince = null);

    Task<IEnumerable<User>?> SearchUsers(int accountId, string query);
}