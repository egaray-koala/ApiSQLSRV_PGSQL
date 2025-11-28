using System.Data;
using System.Data.Common;
using ApiSQLSRV_PGSQL.Models;

namespace ApiSQLSRV_PGSQL.Sync;

public class RelationalDatabaseAdapter
{
    private readonly DbConnection _connection;
    private readonly DatabaseDialect _dialect;

    public RelationalDatabaseAdapter(DbConnection connection, DatabaseDialect dialect)
    {
        _connection = connection;
        _dialect = dialect;
    }

    public DatabaseDialect Dialect => _dialect;

    public async Task<List<Dictionary<string, object?>>> ReadRowsAsync(TableSyncRule rule, CancellationToken cancellationToken)
    {
        var columns = await EnsureColumnsAsync(rule, cancellationToken);
        await EnsureConnectionAsync(cancellationToken);

        var columnList = string.Join(", ", columns.Select(EscapeIdentifier));
        var tableName = EscapeCompositeIdentifier(rule.GetTableName(_dialect));
        var query = $"SELECT {columnList} FROM {tableName}";

        using var command = _connection.CreateCommand();
        command.CommandText = query;

        var rows = new List<Dictionary<string, object?>>();
        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var column in columns)
            {
                var value = reader[column];
                row[column] = value is DBNull ? null : value;
            }

            rows.Add(row);
        }

        return rows;
    }

    public async Task UpsertBatchAsync(TableSyncRule rule, IReadOnlyCollection<Dictionary<string, object?>> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return;
        }

        await EnsureConnectionAsync(cancellationToken);
        var columns = await EnsureColumnsAsync(rule, cancellationToken);
        var tableName = rule.GetTableName(_dialect);

        foreach (var row in rows)
        {
            using var command = _connection.CreateCommand();
            BuildUpsertCommand(command, tableName, columns, rule.PrimaryKeys, row);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private void BuildUpsertCommand(DbCommand command, string tableName, IReadOnlyCollection<string> columns, IReadOnlyCollection<string> primaryKeys, Dictionary<string, object?> row)
    {
        if (primaryKeys.Count == 0)
        {
            throw new InvalidOperationException($"La tabla {tableName} no tiene claves primarias configuradas.");
        }

        var escapedTable = EscapeCompositeIdentifier(tableName);
        var escapedColumns = columns.Select(EscapeIdentifier).ToList();
        var parameterNames = columns.Select(GenerateParameterName).ToList();
        var nonKeyColumns = columns.Where(c => !primaryKeys.Contains(c, StringComparer.OrdinalIgnoreCase)).ToList();

        foreach (var column in columns)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = GenerateParameterName(column);
            parameter.Value = row.TryGetValue(column, out var value) && value is not null ? value : DBNull.Value;
            command.Parameters.Add(parameter);
        }

        var whereClause = string.Join(" AND ", primaryKeys.Select(pk => $"{EscapeIdentifier(pk)} = {GenerateParameterName(pk)}"));

        if (_dialect == DatabaseDialect.Postgres)
        {
            var insertColumns = string.Join(", ", escapedColumns);
            var insertValues = string.Join(", ", parameterNames);
            var conflictTargets = string.Join(", ", primaryKeys.Select(EscapeIdentifier));
            var updateAssignments = nonKeyColumns.Count == 0
                ? string.Empty
                : string.Join(", ", nonKeyColumns.Select(c => $"{EscapeIdentifier(c)} = EXCLUDED.{EscapeIdentifier(c)}"));

            var updateClause = nonKeyColumns.Count == 0 ? " DO NOTHING" : $" DO UPDATE SET {updateAssignments}";

            command.CommandText = $"INSERT INTO {escapedTable} ({insertColumns}) VALUES ({insertValues}) ON CONFLICT ({conflictTargets}){updateClause};";
            return;
        }

        var insertColumnsSql = string.Join(", ", escapedColumns);
        var insertValuesSql = string.Join(", ", parameterNames);

        if (nonKeyColumns.Count == 0)
        {
            command.CommandText = $"IF NOT EXISTS (SELECT 1 FROM {escapedTable} WHERE {whereClause}) INSERT INTO {escapedTable} ({insertColumnsSql}) VALUES ({insertValuesSql});";
            return;
        }

        var updateSet = string.Join(", ", nonKeyColumns.Select(c => $"{EscapeIdentifier(c)} = {GenerateParameterName(c)}"));
        command.CommandText = $@"UPDATE {escapedTable} SET {updateSet} WHERE {whereClause};
IF @@ROWCOUNT = 0
BEGIN
    INSERT INTO {escapedTable} ({insertColumnsSql}) VALUES ({insertValuesSql});
END";
    }

    private async Task<List<string>> EnsureColumnsAsync(TableSyncRule rule, CancellationToken cancellationToken)
    {
        if (rule.Columns is { Count: > 0 })
        {
            return rule.Columns;
        }

        var tableName = rule.GetTableName(_dialect);
        var (schema, table) = SplitCompositeTableName(tableName);
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = @tableName AND (@schema IS NULL OR TABLE_SCHEMA = @schema) ORDER BY ORDINAL_POSITION;";

        var tableParameter = command.CreateParameter();
        tableParameter.ParameterName = "@tableName";
        tableParameter.Value = table;
        command.Parameters.Add(tableParameter);

        var schemaParameter = command.CreateParameter();
        schemaParameter.ParameterName = "@schema";
        schemaParameter.Value = string.IsNullOrWhiteSpace(schema) ? DBNull.Value : schema;
        command.Parameters.Add(schemaParameter);

        await EnsureConnectionAsync(cancellationToken);
        var columns = new List<string>();
        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            columns.Add(reader.GetString(0));
        }

        if (columns.Count == 0)
        {
            throw new InvalidOperationException($"No se encontraron columnas para la tabla {tableName} en {_dialect}.");
        }

        rule.Columns = columns;
        return columns;
    }

    private async Task EnsureConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection.State != ConnectionState.Open)
        {
            await _connection.OpenAsync(cancellationToken);
        }
    }

    private string EscapeCompositeIdentifier(string identifier)
    {
        var parts = identifier.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join('.', parts.Select(EscapeIdentifier));
    }

    private string EscapeIdentifier(string identifier)
    {
        return _dialect switch
        {
            DatabaseDialect.SqlServer => $"[{identifier}]",
            _ => $"\"{identifier}\""
        };
    }

    private static (string? Schema, string Table) SplitCompositeTableName(string tableName)
    {
        var parts = tableName.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 1)
        {
            return (null, parts[0]);
        }

        var schema = string.Join('.', parts.Take(parts.Length - 1));
        return (schema, parts.Last());
    }

    private static string GenerateParameterName(string columnName) => $"@{columnName}";
}
