using FeedForward.DAL;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Infrastructure;

// SQL Server test database "FeedForward_Test" on LocalDB, recreated with the real migrations for every test class
// (AGENTS: Tests). The development database FeedForwardDb is never touched.
public class TestDatabase
{
    // FEEDFORWARD_TEST_DB: another database name, so two checkouts can run the tests at the same time.
    private static readonly string DatabaseName = Environment.GetEnvironmentVariable("FEEDFORWARD_TEST_DB") is { Length: > 0 } name ? name : "FeedForward_Test";

    private static readonly string ConnectionString =
        $@"Server=(localdb)\MSSQLLocalDB;Database={DatabaseName};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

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
