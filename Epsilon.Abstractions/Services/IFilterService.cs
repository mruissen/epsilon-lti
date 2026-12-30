using Epsilon.Abstractions.Canvas.GraphQl;
using User = Epsilon.Abstractions.Canvas.Rest.User;

namespace Epsilon.Abstractions.Services;

public interface IFilterService
{
    Task<IEnumerable<EnrollmentTerm>> GetParticipatedTerms(string studentId);
    Task<IEnumerable<User>> GetAccessibleStudents();
}



