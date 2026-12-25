using Epsilon.Abstractions.Canvas.Rest;
namespace Epsilon.Abstractions.Services;

public interface IEduBadgeService
{
    Task<Dictionary<string, List<LearningDomainSubmission>>> GetData(IEnumerable<User> students, DateTime from, DateTime to);

    Task<string> WriteDocument(Dictionary<string, List<LearningDomainSubmission>> data);
}