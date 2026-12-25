using Epsilon.Abstractions.Persistence;
using Epsilon.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Epsilon.UnitTest.Persistence;

public sealed class EntityFrameworkReadOnlyRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = new SqliteConnection("Data Source=:memory:");
    private readonly ItemContext _context;
    private readonly EntityFrameworkReadOnlyRepository<ItemContext, Item> _repository;

    public EntityFrameworkReadOnlyRepositoryTests()
    {
        _connection.Open();
        _context = new ItemContext(new DbContextOptionsBuilder<ItemContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _context.AddRange(
            new Item { Name = "a", Parts = { new Part { Name = "a1", }, }, },
            new Item { Name = "b", },
            new Item { Name = "c", }
        );
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _repository = new EntityFrameworkReadOnlyRepository<ItemContext, Item>(_context);
    }

    [Fact]
    public async Task Filter_ReturnsOnlyWhatMatches()
    {
        Assert.Equal("b", (await _repository.SingleOrDefaultAsync(static i => i.Name == "b"))?.Name);
        Assert.Null(await _repository.SingleOrDefaultAsync(static i => i.Name == "b' OR '1'='1"));
        Assert.Equal(2, await _repository.CountAsync(static i => i.Name != "a"));
        Assert.False(await _repository.AnyAsync(static i => i.Name == "d"));
    }

    [Fact]
    public async Task All_AppliesOrderSkipAndTake()
    {
        var items = await _repository.AllToListAsync(static q => q.OrderByDescending(static i => i.Name), skip: 1, take: 1);

        Assert.Equal("b", Assert.Single(items)?.Name);
    }

    [Fact]
    public async Task Related_AreOnlyLoadedWhenIncluded()
    {
        Assert.Empty((await _repository.SingleOrDefaultAsync(static i => i.Name == "a"))!.Parts);
        _context.ChangeTracker.Clear();

        Assert.Equal("a1", Assert.Single((await _repository.SingleOrDefaultAsync(static i => i.Name == "a", [nameof(Item.Parts),]))!.Parts).Name);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private sealed class ItemContext : DbContext
    {
        public ItemContext(DbContextOptions<ItemContext> options) : base(options)
        {
        }

        public DbSet<Item> Items => Set<Item>();
    }

    private sealed record Item : Entity<int>
    {
        public required string Name { get; init; }

        public ICollection<Part> Parts { get; } = new List<Part>();
    }

    private sealed record Part : Entity<int>
    {
        public required string Name { get; init; }
    }
}
