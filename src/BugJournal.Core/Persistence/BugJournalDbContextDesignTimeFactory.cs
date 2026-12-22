using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BugJournal.Core.Persistence;

public sealed class BugJournalDbContextDesignTimeFactory : IDesignTimeDbContextFactory<BugJournalDbContext>
{
    public BugJournalDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<BugJournalDbContext>();
        optionsBuilder.UseSqlite("Data Source=bugjournal-design.db");
        return new BugJournalDbContext(optionsBuilder.Options);
    }
}
