using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace ConsumerComplaint.Infrastructure.Persistence;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var basePath = Path.Combine(Directory.GetCurrentDirectory(), "..", "ConsumerComplaint.Web");
        if (!Directory.Exists(basePath))
            basePath = Directory.GetCurrentDirectory();

        var config = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var (provider, connectionString) = DatabaseConnectionHelper.Resolve(config);
        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();

        if (provider == DatabaseProviderType.PostgreSql)
        {
            optionsBuilder.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(DependencyInjection.PostgresMigrationsAssembly));
        }
        else
        {
            optionsBuilder.UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName));
        }

        return new ApplicationDbContext(optionsBuilder.Options);
    }
}
