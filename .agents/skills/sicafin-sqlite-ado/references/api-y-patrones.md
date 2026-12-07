# API y patrones de `Microsoft.Data.Sqlite.Core` 10.0.15 en C# 14

Catálogo verificado contra `Microsoft.Data.Sqlite.Core 10.0.15` (`lib/net8.0/Microsoft.Data.Sqlite.xml`, 353 miembros, 0 obsoletos).

## 1. Dónde SÍ y dónde NO usar `Microsoft.Data.Sqlite.Core` directo

- **SÍ**: fábrica de conexiones, `BeginTransaction(deferred: false)` (`BEGIN IMMEDIATE`), funciones SQL personalizadas (`CreateFunction` / `CreateAggregate` / `CreateCollation`), respaldos en caliente (`BackupDatabase`), streaming de binarios (`SqliteBlob`), inserciones masivas con comando preparado y proyectos AOT nativos.
- **NO**: escribir 500 líneas de `reader.GetString(0)` / `reader.GetInt64(1)` a mano cuando Dapper ya está disponible y no hay restricción AOT.

## 2. `SqliteConnectionStringBuilder` (12 propiedades verificadas)

`DataSource`, `Mode` (`ReadWriteCreate`, `ReadWrite`, `ReadOnly`, `Memory`), `Cache` (`Default`, `Private`, `Shared`), `Pooling`, `DefaultTimeout` (segundos, default 30), `ForeignKeys` (`bool?`), `RecursiveTriggers`, `Password`, `Vfs`.

```csharp
var csb = new SqliteConnectionStringBuilder
{
    DataSource = rutaDb,
    Mode = SqliteOpenMode.ReadWrite,
    Pooling = false,
    DefaultTimeout = 15,
    ForeignKeys = true,
};
```

## 3. Métodos clave de `SqliteConnection` (51 métodos verificados)

- **Transacciones**: `BeginTransaction(IsolationLevel.Serializable, deferred: false)` → ejecuta `BEGIN IMMEDIATE` (adquiere lock de escritura al inicio y respeta `busy_timeout`).
- **Funciones escalares / agregados / colaciones**: `CreateFunction<TResult>(nombre, Func<TResult>, isDeterministic: true)`, `CreateAggregate<TContext, TResult>(...)`, `CreateCollation(nombre, Comparison<string>)`.
- **Respaldo en caliente**: `BackupDatabase(SqliteConnection destination)` (y sobrecarga con nombres de base `"main"`).
- **Pool**: `ClearPool(SqliteConnection)`, `ClearAllPools()`.
- **Extensiones**: `EnableExtensions(bool)`, `LoadExtension(string)`.

## 4. Inserción masiva rápida y streaming `SqliteBlob` (C# 14)

```csharp
// Carga masiva: un solo SqliteCommand preparado dentro de BEGIN IMMEDIATE
public static void InsertarLote(SqliteConnection cn, IReadOnlyList<(string Id, long Monto)> filas)
{
    using var tx = cn.BeginTransaction(deferred: false);
    using var cmd = cn.CreateCommand();
    cmd.Transaction = tx;
    cmd.CommandText = "INSERT INTO mov(id, monto) VALUES ($id, $monto);";

    var pId = cmd.Parameters.Add("$id", SqliteType.Text);
    var pMonto = cmd.Parameters.Add("$monto", SqliteType.Integer);
    cmd.Prepare();

    foreach (var (id, monto) in filas)
    {
        pId.Value = id;
        pMonto.Value = monto;
        cmd.ExecuteNonQuery();
    }

    tx.Commit();
}

// Streaming de BLOB sin cargar todo en RAM (requiere rowid)
public static void CopiarAdjunto(SqliteConnection cn, long rowId, Stream destino)
{
    using var blob = new SqliteBlob(cn, "archivo_binario", "contenido", rowId, readOnly: true);
    blob.CopyTo(destino);
}
```

## 5. Diagnóstico de errores (`SqliteException`)

- `ex.SqliteErrorCode`: código primario (p. ej. `5` = `SQLITE_BUSY`, `19` = `SQLITE_CONSTRAINT`).
- `ex.SqliteExtendedErrorCode`: código extendido (p. ej. `2067` = `SQLITE_CONSTRAINT_UNIQUE`, `787` = `SQLITE_CONSTRAINT_FOREIGNKEY`, `1811` = `SQLITE_CONSTRAINT_TRIGGER`).

## 6. Antipatrones a evitar

- **Dejar `BeginTransaction()` sin `deferred: false` en escrituras concurrentes**: falla inmediatamente con `SQLITE_BUSY` al intentar promover de lectura a escritura.
- **Usar `Cache = SqliteCacheMode.Shared` con WAL**: el modo *shared cache* está desaconsejado por el propio equipo de SQLite y causa bloqueos innecesarios.
- **Dejar `Pooling = true` al rotar/reemplazar archivos `.db`**: Windows bloquea el archivo aunque hayas llamado `Dispose()` hasta que invoques `SqliteConnection.ClearPool(cn)`.
- **No pasar `DBNull.Value` para parámetros nulos**: en `SqliteParameter.Value`, asignar `null` lanza excepción al ejecutar; usar `(object?)valor ?? DBNull.Value`.
