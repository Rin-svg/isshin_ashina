using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IsshinAsshina.Infrastructure.Persistence;

public sealed class IsshinDbContextFactory : IDesignTimeDbContextFactory<IsshinDbContext>
{
    public IsshinDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<IsshinDbContext>()
            .UseSqlite("Data Source=IsshinAsshina.db")
            .Options;

        return new IsshinDbContext(options);
    }
}
