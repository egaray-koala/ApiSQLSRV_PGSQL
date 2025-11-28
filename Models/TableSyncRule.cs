namespace ApiSQLSRV_PGSQL.Models;

public class TableSyncRule
{
    public string SqlServerTable { get; set; } = string.Empty;

    public string? PostgresTable { get; set; }

    public List<string> PrimaryKeys { get; set; } = new();

    public List<string> Columns { get; set; } = new();

    public string GetTableName(DatabaseDialect dialect)
    {
        return dialect == DatabaseDialect.SqlServer
            ? SqlServerTable
            : string.IsNullOrWhiteSpace(PostgresTable) ? SqlServerTable : PostgresTable;
    }
}

public enum DatabaseDialect
{
    SqlServer,
    Postgres
}
