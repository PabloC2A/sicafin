---
name: sicafin-sqlite-ado
description: "Trigger: Microsoft.Data.Sqlite, SqliteConnection, SqliteCommand, SqliteTransaction, SqliteConnectionStringBuilder, SqliteBlob, BackupDatabase, CreateFunction, BEGIN IMMEDIATE, Pooling. Enseña cuándo, dónde y cómo usar Microsoft.Data.Sqlite.Core 10.0.15 en C# 14/.NET 10."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Diseña, implementa y depura acceso directo a SQLite en C# 14 / .NET 10 con **`Microsoft.Data.Sqlite.Core` 10.0.15** (`net8.0`/`net10.0`). Fuentes: XML docs compilados de `Microsoft.Data.Sqlite.Core 10.0.15` (353 miembros, 0 obsoletos).

## Hard Rules

- **Con `Microsoft.Data.Sqlite.Core` inicializar explícitamente el proveedor nativo** (`SQLitePCL.Batteries_V2.Init()` o `SQLitePCL.raw.SetProvider(...)`) al arrancar, ya que el paquete `.Core` no incluye bundle nativo (permite enchufar `SQLite3MC.PCLRaw.bundle` u otro motor).
- **Usar `BeginTransaction(deferred: false)` para escrituras concurrentes (`BEGIN IMMEDIATE`)**: por defecto `BeginTransaction()` abre una transacción `DEFERRED` que al escalar a escritura falla inmediatamente con `SQLITE_BUSY` ignorando `busy_timeout`.
- **Configurar `Pooling = false` cuando uses funciones/PRAGMAs por sesión o cifrado/rotación de archivo**: con el pool activo, cerrar una conexión mantiene el archivo `.db` abierto (bloquea `File.Delete`, `rekey` o reemplazo de archivo) y puede reutilizar estado de sesión. Si usás pool, llamar `SqliteConnection.ClearPool(cn)` antes de manipular el archivo.
- **Mapear tipos SQLite con conciencia de afinidad**: SQLite solo almacena `INTEGER` (`long`), `REAL` (`double`), `TEXT` (`string`), `BLOB` (`byte[]`) y `NULL`. Nunca almacenar montos financieros en `REAL` (`double`); usar `long` centavos o `TEXT` ISO para fechas (`yyyy-MM-dd`).
- **Usar `SqliteBlob` para binarios grandes** (PDFs, adjuntos, imágenes) en lugar de cargar `byte[]` completos en RAM.
- **Usar `SqliteConnection.BackupDatabase(destino)` para respaldos en caliente** sin cerrar lectores ni copiar archivos `.db`/`.wal` a mano mientras hay escritura activa.
- **Cuándo SÍ vs cuándo NO usar `Microsoft.Data.Sqlite.Core` directo**: usar para infraestructura de conexión, `BackupDatabase`, `CreateFunction`/`CreateCollation`, `SqliteBlob` streaming, carga masiva con `SqliteCommand.Prepare()` reutilizado o aplicaciones AOT sin Dapper; para mapeo ergonómico de consultas usar Dapper encima de `SqliteConnection`.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Catálogo completo de `SqliteConnection`, `SqliteConnectionStringBuilder`, `SqliteBlob`, `CreateFunction`, `BackupDatabase`, patrones C# 14 y antipatrones | `references/api-y-patrones.md` |
| Cifrado en reposo con SQLite3MC (`PRAGMA cipher`/`key`/`rekey`) | `.agents/skills/sicafin-sqlite3mc/SKILL.md` |
| Mapeo de consultas con Dapper 2.1.100 | `.agents/skills/sicafin-dapper/SKILL.md` |

## Execution Steps

1. Inicializar el proveedor nativo (`SQLitePCL`) una vez al arranque y construir la cadena con `SqliteConnectionStringBuilder`.
2. Aplicar PRAGMAs de sesión al abrir (`foreign_keys`, `busy_timeout`, `journal_mode`) y registrar funciones escalares con `CreateFunction` si el esquema/triggers las requieren.
3. Usar `BeginTransaction(deferred: false)` para toda unidad de trabajo de escritura, `SqliteBlob` para binarios grandes y `BackupDatabase` para copias consistentes.
4. Probar concurrencia real (`SQLITE_BUSY`), manejo de `SqliteException.SqliteErrorCode` / `SqliteExtendedErrorCode` y cierre limpio de archivo.

## Output Contract

Código mínimo en C# 14 sobre `Microsoft.Data.Sqlite.Core 10.0.15` con transacciones `IMMEDIATE`, parámetros tipados, manejo explícito de pool/errores y prueba real verificada.

## References

- `references/api-y-patrones.md`
- `.agents/skills/sicafin-sqlite3mc/SKILL.md`
- `.agents/skills/sicafin-dapper/SKILL.md`
