using System.ComponentModel.DataAnnotations;
using Epsilon.Abstractions.Persistence;

namespace Epsilon.Abstractions;

public record LearningDomainTypeSet : Entity<Guid>
{
    [Required]
    public IEnumerable<LearningDomainType> Types { get; set; } = null!;
}