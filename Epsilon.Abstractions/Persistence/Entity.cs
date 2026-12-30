using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Epsilon.Abstractions.Persistence;

public abstract record Entity<TKey> : IEntity<TKey>
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public TKey Id { get; set; } = default!;

    object IEntity.Id
    {
        get => Id!;
        init => Id = value is TKey key ? key : throw new ArgumentException("The key of an entity should have the type of its id", nameof(value));
    }
}
