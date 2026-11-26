# SCRUM-80 · Fábrica de conexiones y prueba de arranque

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 1 · 6 · Highest |

## Objetivo

Única fábrica de conexiones: pragmas, funciones sha256() y ctx_sesion(), clave de cifrado SQLite3 Multiple Ciphers (`ADR-031`) y verificación de la versión de esquema.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general).

**Backend Developer**

- `src/SICAFIN.Infraestructura.Datos/Conexion/FabricaConexiones.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Conexion/VerificacionArranque.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Conexion/FuncionesSql.cs` · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/Infraestructura/FabricaConexionesPruebas.cs` · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-80/CA-n")]`.

- **CA-1.** Ningún repositorio abre conexiones por su cuenta.
- **CA-2.** Requiere `Microsoft.Data.Sqlite.Core` (`10.0.15`, línea LTS .NET 10; nunca `Microsoft.Data.Sqlite`) junto con `SQLite3MC.PCLRaw.bundle` (`2.7.1`, `>= 2.7.1`, MIT; nunca más de un bundle SQLitePCLRaw), en esquema compatible SQLCipher v4 (`file:<ruta>?cipher=sqlcipher&legacy=4`) entregando la clave por `SqliteConnectionStringBuilder.Password` (nunca por concatenación). Al arrancar verifica que el encabezado del archivo principal no comienza con `"SQLite format 3"`, que la base no abre sin clave, `foreign_keys`, `WAL`, `synchronous FULL`, funciones registradas y versión de esquema (`PRAGMA user_version`); si falla cualquiera de estas verificaciones, la aplicación no opera. Cuando `user_version < esperada`, la fábrica expone un estado controlado de modo restringido de arranque sin invocar a `SCRUM-140`, permitiendo únicamente administración técnica (`CU-D16.1`/`CU-D16.2`) y bloqueando la operación normal hasta migrar.
- **CA-3.** La clave de cifrado llega a la fábrica en sus opciones, protegida en producción mediante Windows DPAPI (`System.Security.Cryptography.ProtectedData`, ámbito `DataProtectionScope.CurrentUser`) vinculada a una cuenta dedicada de servicio Windows con `LoadUserProfile = true` (`Datos:ClaveBase` cifrada en configuración o variable de entorno en laboratorio controlado), nunca en el código ni en archivos en claro del repositorio (`ADR-031`). Sin clave, la fábrica no abre la base y el error no muestra la clave (clave errónea devuelve error limpio `SQLite Error 26: 'file is not a database'`, distinto del diagnóstico de corrupción en páginas internas detectado sin excepción de apertura mediante `PRAGMA integrity_check` —`code=-1`, `*** in database main ***`—). La rotación de clave (`PRAGMA cipher='sqlcipher'; PRAGMA legacy=4; PRAGMA rekey='…';`, piso mínimo obligatorio `>= 2.7.1`) exige respaldo cifrado verificado previo, cierre y reapertura con la nueva clave, rechazo de la anterior y verificación de cabecera no-plana.
- **CA-4.** Prueba con base cifrada: la prueba cifra en una carpeta temporal una copia reconstruida o respaldada con `SqliteConnection.BackupDatabase` hacia destino cifrado (`cipher=sqlcipher&legacy=4`) con una clave generada en la propia prueba (sin archivos intermedios sin cifrar); la fábrica la abre con esa clave y la verificación de arranque pasa, y con otra clave no la abre. Las demás pruebas usan copias sin cifrar exclusivamente mediante una opción **`internal`** de prueba de la fábrica (`InternalsVisibleTo("SICAFIN.Pruebas")`), que ni la API pública ni la configuración de `SICAFIN.Servicio` exponen.
- **CA-5 (Compactación incremental sobre base cifrada · `ADR-031`).** Sobre una copia temporal cifrada con `auto_vacuum = INCREMENTAL`, insertar y borrar un lote de filas para generar páginas libres (`freelist_count > 0`), ejecutar `PRAGMA incremental_vacuum;` y `PRAGMA wal_checkpoint(TRUNCATE);`, y verificar que se reducen las páginas y el tamaño del archivo (`freelist_count = 0`) con `PRAGMA integrity_check = ok` (control continuo frente al riesgo de `autovacuum` en SQLite3MC documentado en `ADR-031`).
- **CA-6 (Costo de apertura de la base cifrada · `ADR-039`).** Una prueba abre y cierra `100` conexiones a una copia cifrada de `caja-inicial.db` con la clave derivada (`cipher=sqlcipher&legacy=4`) y con una clave cruda aleatoria de `256` bits, registra el tiempo por apertura de cada modalidad y comprueba si la clave cruda abre la base con `legacy=4`. El resultado se registra en `ADR-039` y decide entre la alternativa de clave cruda y la de conexiones de vida larga antes de cerrar `U-01`. **Resultado (`25/11/2026`):** mediana `41`–`79 ms` con clave cruda frente a `207`–`433 ms` con clave derivada; `ADR-039` aceptado con clave cruda y `Pooling=False`.

## Depende de o invoca

U-00
