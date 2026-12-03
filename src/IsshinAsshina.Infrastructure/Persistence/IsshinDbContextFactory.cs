using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Data.Sqlite;
using System.IO;
using IsshinAsshina.Infrastructure.Security;

namespace IsshinAsshina.Infrastructure.Persistence;

public sealed class IsshinDbContextFactory : IDesignTimeDbContextFactory<IsshinDbContext>
{
    public IsshinDbContext CreateDbContext(string[] args)
    {
        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IsshinAsshina");
        Directory.CreateDirectory(dataDirectory);
        var databasePath = Path.Combine(dataDirectory, "IsshinAsshina.db");
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true
        }.ToString();
        var options = new DbContextOptionsBuilder<IsshinDbContext>()
            .UseSqlite(connectionString)
            .Options;

        return new IsshinDbContext(
            options,
            new DpapiPassengerDataProtector(Path.Combine(dataDirectory, "passenger-data-key.bin")));
    }
}
