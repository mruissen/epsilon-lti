using Epsilon.Abstractions;
using Epsilon.Data;
using Microsoft.EntityFrameworkCore;

namespace Epsilon.UnitTest.Data;

public class LearningDomainDbContextTests
{
    [Fact]
    public void Model_HasTheConfiguredKeyAndJoinTable()
    {
        using var context = new LearningDomainDbContext(new DbContextOptionsBuilder<LearningDomainDbContext>().UseSqlite("DataSource=:memory:").Options);

        var key = context.Model.FindEntityType(typeof(LearningDomainOutcome))!.FindPrimaryKey()!;
        Assert.Equal(new[] { "Id", "TenantId", }, key.Properties.Select(static p => p.Name));

        var types = context.Model.FindEntityType(typeof(LearningDomainTypeSet))!.FindSkipNavigation(nameof(LearningDomainTypeSet.Types))!;
        Assert.Equal("LearningDomainTypeSetTypes", types.JoinEntityType.GetTableName());
        Assert.Equal(nameof(LearningDomainType.Sets), types.Inverse.Name);
    }
}
