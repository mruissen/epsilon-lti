using Epsilon.Abstractions.Persistence;

namespace Epsilon.UnitTest.Persistence;

public class EntityTests
{
    [Fact]
    public void Id_IsTheSameThroughTheInterface()
    {
        IEntity entity = new Item { Id = 7, };

        Assert.Equal(7, entity.Id);
    }

    [Fact]
    public void Id_CanBeSetThroughTheInterface()
    {
        Assert.Equal(7, Create<Item>(7).Id);
    }

    [Theory]
    [InlineData("7")]
    [InlineData(null)]
    public void Id_OfAnotherType_IsRefused(object? id)
    {
        Assert.Throws<ArgumentException>(() => Create<Item>(id!));
    }

    private static T Create<T>(object id)
        where T : IEntity, new()
    {
        return new T { Id = id, };
    }

    private sealed record Item : Entity<int>;
}
