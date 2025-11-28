namespace ApiSQLSRV_PGSQL.Models;

public class AppSettings
{
    public ConnectionSettings ConnectionStrings { get; set; } = new();

    public List<TableSyncRule> Tables { get; set; } = new();
}

public class ConnectionSettings
{
    public string SqlServer { get; set; } = string.Empty;

    public string Postgres { get; set; } = string.Empty;
}
