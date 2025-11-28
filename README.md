# ApiSQLSRV_PGSQL

Aplicación de consola para sincronizar tablas específicas entre SQL Server y PostgreSQL. Permite:

1. Sincronizar de una sola vía (SQL Server → PostgreSQL).
2. Sincronizar de una sola vía (PostgreSQL → SQL Server).
3. Sincronizar en ambas direcciones en una sola ejecución.

## Configuración

1. Ajusta las cadenas de conexión y las tablas en `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "SqlServer": "Server=localhost;Database=YourDb;User Id=sa;Password=YourPassword;TrustServerCertificate=True;",
    "Postgres": "Host=localhost;Database=your_db;Username=postgres;Password=YourPassword;Include Error Detail=true;"
  },
  "Tables": [
    {
      "SqlServerTable": "dbo.Products",
      "PostgresTable": "public.products",
      "PrimaryKeys": ["Id"],
      "Columns": ["Id", "Name", "Price", "UpdatedAt"]
    }
  ]
}
```

- `SqlServerTable` y `PostgresTable` pueden incluir esquema (ejemplo: `dbo.Products`).
- `PrimaryKeys` es obligatorio para construir los `UPSERT`.
- `Columns` es opcional: si se omite, las columnas se infieren desde el esquema de la base de datos.

## Ejecución

> Requiere .NET 8 SDK. Si el comando `dotnet` no está disponible, instálalo antes de continuar.

Ejemplos:

- Bidireccional (valor por defecto):
  ```bash
  dotnet run -- Bidirectional
  ```
- Solo SQL Server → PostgreSQL:
  ```bash
  dotnet run -- sql-to-pg
  ```
- Solo PostgreSQL → SQL Server:
  ```bash
  dotnet run -- pg-to-sql
  ```

El programa muestra en consola el progreso y cuántas filas se sincronizan por tabla.
