namespace Epsilon.Abstractions.Services;

public interface ILearningDomainService
{
    Task<LearningDomain?> GetDomain(string name);

    Task<IEnumerable<LearningDomainOutcome?>> GetOutcomes();

    Task<LearningDomain?> GetDomainFromResults(IEnumerable<LearningDomainSubmission> submissions);

    IEnumerable<LearningDomain?> GetDomainsFromTenant();
}