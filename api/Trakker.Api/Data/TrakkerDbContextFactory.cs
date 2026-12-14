using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Trakker.Api.Data;

public class TrakkerDbContextFactory : IDesignTimeDbContextFactory<TrakkerDbContext>
{
    public TrakkerDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TrakkerDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=trakker;Username=postgres;Password=postgres";

        optionsBuilder.UseNpgsql(connectionString);
        return new TrakkerDbContext(optionsBuilder.Options);
    }
}
