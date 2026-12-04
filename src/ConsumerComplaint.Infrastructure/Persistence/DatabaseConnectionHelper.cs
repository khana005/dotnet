using Microsoft.Extensions.Configuration;
using Npgsql;

namespace ConsumerComplaint.Infrastructure.Persistence;

public enum DatabaseProviderType
{
    SqlServer,
    PostgreSql,
    Sqlite
}

public static class DatabaseConnectionHelper
{
    public static (DatabaseProviderType Provider, string ConnectionString) Resolve(IConfiguration configuration)
    {
        var explicitProvider = configuration["Database:Provider"];
        var databaseUrl = configuration["DATABASE_URL"] ?? Environment.GetEnvironmentVariable("DATABASE_URL");
        var defaultConn = configuration.GetConnectionString("DefaultConnection");

        if (string.Equals(explicitProvider, "Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var sqliteConn = string.IsNullOrWhiteSpace(defaultConn) || defaultConn.Contains("localdb", StringComparison.OrdinalIgnoreCase)
                ? "Data Source=App_Data/ConsumerComplaintDev.db"
                : defaultConn;
            return (DatabaseProviderType.Sqlite, sqliteConn);
        }

        if (!string.IsNullOrWhiteSpace(databaseUrl) &&
            (databaseUrl.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
             databaseUrl.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)))
        {
            return (DatabaseProviderType.PostgreSql, ConvertPostgresUrlToConnectionString(databaseUrl));
        }

        if (string.Equals(explicitProvider, "PostgreSQL", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(explicitProvider, "Postgres", StringComparison.OrdinalIgnoreCase))
        {
            var raw = !string.IsNullOrWhiteSpace(defaultConn) ? defaultConn : databaseUrl ?? string.Empty;
            if (raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            {
                raw = ConvertPostgresUrlToConnectionString(raw);
            }
            if (string.IsNullOrWhiteSpace(raw))
                throw new InvalidOperationException("Database:Provider is set to PostgreSQL, but neither ConnectionStrings:DefaultConnection nor DATABASE_URL is configured.");

            return (DatabaseProviderType.PostgreSql, raw);
        }

        if (!string.IsNullOrWhiteSpace(defaultConn) &&
            defaultConn.Contains("Host=", StringComparison.OrdinalIgnoreCase))
        {
            return (DatabaseProviderType.PostgreSql, defaultConn);
        }

        var sqlServerConn = string.IsNullOrWhiteSpace(defaultConn)
            ? "Server=(localdb)\\MSSQLLocalDB;Database=ConsumerComplaintDB;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
            : defaultConn;

        return (DatabaseProviderType.SqlServer, sqlServerConn);
    }

    public static string ConvertPostgresUrlToConnectionString(string databaseUrl)
    {
        var uri = new Uri(databaseUrl);
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = Uri.UnescapeDataString(userInfo[0]);
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
        var database = uri.AbsolutePath.TrimStart('/');
        var port = uri.Port > 0 ? uri.Port : 5432;
        var isLocal = string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(uri.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase);

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = port,
            Database = database,
            Username = username,
            Password = password,
            SslMode = isLocal ? SslMode.Prefer : SslMode.Require,
            Pooling = true,
            MaxPoolSize = 20
        };

        return builder.ConnectionString;
    }
}
