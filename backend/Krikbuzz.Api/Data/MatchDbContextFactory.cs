using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Krikbuzz.Api.Data;

public sealed class MatchDbContextFactory : IDesignTimeDbContextFactory<MatchDbContext>
{
    public MatchDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MatchDbContext>()
            .UseNpgsql("Host=localhost;Database=krikbuzz_live;Username=postgres")
            .Options;
        return new MatchDbContext(options);
    }
}
