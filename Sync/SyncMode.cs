namespace ApiSQLSRV_PGSQL.Sync;

public enum SyncMode
{
    SqlServerToPostgres,
    PostgresToSqlServer,
    Bidirectional
}

public static class SyncModeHelper
{
    public static SyncMode Parse(string[] args)
    {
        if (args.Length == 0)
        {
            return SyncMode.Bidirectional;
        }

        var modeArg = args[0].ToLowerInvariant();
        return modeArg switch
        {
            "sql-to-pg" or "sqlserver-to-postgres" => SyncMode.SqlServerToPostgres,
            "pg-to-sql" or "postgres-to-sqlserver" => SyncMode.PostgresToSqlServer,
            "both" or "bidirectional" => SyncMode.Bidirectional,
            _ => SyncMode.Bidirectional
        };
    }
}
