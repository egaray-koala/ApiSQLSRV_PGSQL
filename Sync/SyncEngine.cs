using ApiSQLSRV_PGSQL.Models;

namespace ApiSQLSRV_PGSQL.Sync;

public class SyncEngine
{
    private readonly RelationalDatabaseAdapter _sqlServer;
    private readonly RelationalDatabaseAdapter _postgres;
    private readonly Action<string> _logger;

    public SyncEngine(RelationalDatabaseAdapter sqlServer, RelationalDatabaseAdapter postgres, Action<string>? logger = null)
    {
        _sqlServer = sqlServer;
        _postgres = postgres;
        _logger = logger ?? (_ => { });
    }

    public async Task RunAsync(SyncMode mode, IReadOnlyCollection<TableSyncRule> rules, CancellationToken cancellationToken)
    {
        if (rules.Count == 0)
        {
            _logger("No hay tablas configuradas para sincronizar.");
            return;
        }

        foreach (var rule in rules)
        {
            ValidateRule(rule);
            if (mode is SyncMode.SqlServerToPostgres or SyncMode.Bidirectional)
            {
                await SyncDirectionAsync(_sqlServer, _postgres, rule, "SQL Server -> PostgreSQL", cancellationToken);
            }

            if (mode is SyncMode.PostgresToSqlServer or SyncMode.Bidirectional)
            {
                await SyncDirectionAsync(_postgres, _sqlServer, rule, "PostgreSQL -> SQL Server", cancellationToken);
            }
        }
    }

    private async Task SyncDirectionAsync(RelationalDatabaseAdapter source, RelationalDatabaseAdapter target, TableSyncRule rule, string directionLabel, CancellationToken cancellationToken)
    {
        _logger($"Sincronizando {directionLabel} para la tabla {rule.GetTableName(source.Dialect)}...");
        var rows = await source.ReadRowsAsync(rule, cancellationToken);
        _logger($"{rows.Count} filas obtenidas de {source.Dialect}.");
        await target.UpsertBatchAsync(rule, rows, cancellationToken);
        _logger($"Tabla {rule.GetTableName(target.Dialect)} actualizada en {target.Dialect}.");
    }

    private static void ValidateRule(TableSyncRule rule)
    {
        if (rule.PrimaryKeys.Count == 0)
        {
            throw new InvalidOperationException($"Debe especificar al menos una clave primaria para la tabla {rule.SqlServerTable}.");
        }

        if (string.IsNullOrWhiteSpace(rule.SqlServerTable))
        {
            throw new InvalidOperationException("Debe definir el nombre de la tabla en SQL Server.");
        }
    }
}
