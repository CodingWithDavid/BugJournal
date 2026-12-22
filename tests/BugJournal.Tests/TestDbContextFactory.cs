using BugJournal.Core.Common.Options;
using BugJournal.Core.Common.Security;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Persistence;
using BugJournal.Core.Persistence.Seed;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BugJournal.Tests;

public sealed class TestDbContextFactory : IDbContextFactory<BugJournalDbContext>, IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<BugJournalDbContext> _options;

    public TestDbContextFactory()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<BugJournalDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var ctx = new BugJournalDbContext(_options);
        ctx.Database.EnsureCreated();
        ctx.BugCategories.AddRange(CategorySeedCatalog.BuildEntities());
        ctx.SaveChanges();
    }

    public BugJournalDbContext CreateDbContext() => new(_options);

    public Task<BugJournalDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new BugJournalDbContext(_options));

    public static IOptions<BugJournalOptions> DefaultBugOptions() =>
        Options.Create(new BugJournalOptions
        {
            DefaultPageSize = 20,
            MaxPageSize = 100,
            RecentBugsCount = 8,
            MinPatternOccurrences = 2,
            SimilarBugLimit = 10,
            DuplicateSimilarityThreshold = 0.50,
            BugCodePrefix = "BJ"
        });

    public static ISensitiveDataGuard CreateGuard() => new SensitiveDataGuard();

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
    }
}
