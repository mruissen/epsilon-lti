using Epsilon.Host.WebApi.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Epsilon.UnitTest.Data;

/// <summary>
/// Validates the migrations for the MariaDB version that is deployed. The SQL is generated but not executed, so no server is needed.
/// </summary>
public sealed class MigrationTests : IDisposable
{
    private readonly ApplicationDbContext _context = new ApplicationDbContext(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseMySql("server=unused.test", new MariaDbServerVersion(new Version(10, 11)))
            .Options);

    [Fact]
    public void Migrations_CreateEveryTableAndColumnOfTheModel()
    {
        var script = _context.GetService<IMigrator>().GenerateScript();

        foreach (var table in _context.Model.GetRelationalModel().Tables)
        {
            Assert.Contains($"CREATE TABLE `{table.Name}`", script, StringComparison.Ordinal);
            Assert.All(table.Columns, column => Assert.Contains($"`{column.Name}`", script, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Migrations_CanBeRevertedCompletely()
    {
        var latest = _context.Database.GetMigrations().Last();

        var script = _context.GetService<IMigrator>().GenerateScript(latest, Migration.InitialDatabase);

        Assert.All(
            _context.Model.GetRelationalModel().Tables,
            table => Assert.Contains($"DROP TABLE `{table.Name}`", script, StringComparison.Ordinal));
    }

    [Fact]
    public void Migrations_AreUpToDateWithTheModel()
    {
        var snapshot = _context.GetService<IMigrationsAssembly>().ModelSnapshot!.Model;
        if (snapshot is IMutableModel mutable)
        {
            snapshot = mutable.FinalizeModel();
        }

        snapshot = _context.GetService<IModelRuntimeInitializer>().Initialize(snapshot);
        var differences = _context.GetService<IMigrationsModelDiffer>()
                                  .GetDifferences(snapshot.GetRelationalModel(), _context.GetService<IDesignTimeModel>().Model.GetRelationalModel());

        // Fails when the model changed without a migration. Add one with: dotnet ef migrations add
        Assert.Empty(differences.Select(static d => d.GetType().Name));
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
