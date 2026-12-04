using ConsumerComplaint.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;

namespace ConsumerComplaint.UnitTests;

public class DatabaseConnectionHelperTests
{
    [Fact]
    public void ConvertPostgresUrlToConnectionString_ParsesRenderDatabaseUrlCorrectly()
    {
        var url = "postgres://portal_user:p%40ssw0rd@dpg-xyz.oregon-postgres.render.com:5432/consumer_complaint_prod";

        var connStr = DatabaseConnectionHelper.ConvertPostgresUrlToConnectionString(url);

        Assert.Contains("Host=dpg-xyz.oregon-postgres.render.com", connStr);
        Assert.Contains("Port=5432", connStr);
        Assert.Contains("Database=consumer_complaint_prod", connStr);
        Assert.Contains("Username=portal_user", connStr);
        Assert.Contains("Password=p@ssw0rd", connStr);
        Assert.Contains("SSL Mode=Require", connStr, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Resolve_UsesPostgreSql_WhenDatabaseUrlIsConfigured()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DATABASE_URL"] = "postgresql://user:secret@db.example.com/prod_db"
            })
            .Build();

        var (provider, connStr) = DatabaseConnectionHelper.Resolve(config);

        Assert.Equal(DatabaseProviderType.PostgreSql, provider);
        Assert.Contains("Host=db.example.com", connStr);
        Assert.Contains("Database=prod_db", connStr);
    }

    [Fact]
    public void Resolve_DefaultsToSqlServer_WhenNoPostgresConfigIsProvided()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        var (provider, connStr) = DatabaseConnectionHelper.Resolve(config);

        Assert.Equal(DatabaseProviderType.SqlServer, provider);
        Assert.Contains("ConsumerComplaintDB", connStr);
    }
}
