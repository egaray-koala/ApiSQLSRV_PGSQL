using System.Data.Common;
using Microsoft.Extensions.Configuration;
using Npgsql;
using System.Data.SqlClient;
using ApiSQLSRV_PGSQL.Models;
using ApiSQLSRV_PGSQL.Sync;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
    .AddEnvironmentVariables()
    .Build();

var settings = configuration.Get<AppSettings>() ?? throw new InvalidOperationException("No se pudieron leer las configuraciones");
if (settings.ConnectionStrings is null || string.IsNullOrWhiteSpace(settings.ConnectionStrings.SqlServer) || string.IsNullOrWhiteSpace(settings.ConnectionStrings.Postgres))
{
    throw new InvalidOperationException("Debe configurar las cadenas de conexión para SQL Server y PostgreSQL.");
}

var mode = SyncModeHelper.Parse(args);
Console.WriteLine($"Modo de sincronización: {mode}");

await using var sqlConnection = CreateSqlServerConnection(settings.ConnectionStrings.SqlServer);
await using var postgresConnection = CreatePostgresConnection(settings.ConnectionStrings.Postgres);

var sqlAdapter = new RelationalDatabaseAdapter(sqlConnection, DatabaseDialect.SqlServer);
var postgresAdapter = new RelationalDatabaseAdapter(postgresConnection, DatabaseDialect.Postgres);

var engine = new SyncEngine(sqlAdapter, postgresAdapter, message => Console.WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] {message}"));
await engine.RunAsync(mode, settings.Tables, CancellationToken.None);

Console.WriteLine("Sincronización finalizada");

static DbConnection CreateSqlServerConnection(string connectionString)
{
    return new SqlConnection(connectionString);
}

static DbConnection CreatePostgresConnection(string connectionString)
{
    return new NpgsqlConnection(connectionString);
}
