using System.Collections.ObjectModel;
namespace Epsilon.Abstractions.Services;

public interface IEduBadgeService
{
    Task<Dictionary<string, List<LearningDomainSubmission>>> GetData(Collection<string> searchQuery, DateTime from, DateTime to);

    Task<string> WriteDocument(Dictionary<string, List<LearningDomainSubmission>> data);
}