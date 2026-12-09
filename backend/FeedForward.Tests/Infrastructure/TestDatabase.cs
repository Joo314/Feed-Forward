using FeedForward.DAL;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Infrastructure;

// SQL Server test database "FeedForward_Test" on LocalDB, recreated with the real migrations for every test class
// (AGENTS: Tests). The development database FeedForwardDb is never touched.
public class TestDatabase
{
    private const string ConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=FeedForward_Test;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

    public TestDatabase()
    {
        using var context = NewContext();
        context.Database.EnsureDeleted();
        context.Database.Migrate();
    }

    // A new context = a new request (nothing tracked from earlier steps).
    public AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options);
}
