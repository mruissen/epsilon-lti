namespace Epsilon.Abstractions.Persistence;

public interface IEntity<TKey> : IEntity
{
    new TKey Id { get; set; }
}
