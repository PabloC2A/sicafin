---
applyTo: "src/**/*.cs"
---

# Estándares Backend .NET 10 y C# 14 — SICAFIN

Estas reglas aplican a todo archivo C# dentro de `src/` (con énfasis en `Dominio`, `Aplicacion`, `Infraestructura.*` y `Servicio`).

## 1. Compilador, lenguaje e identidad
- Cumplir estrictamente `AnalysisLevel=10.0`, `TreatWarningsAsErrors=true` y `Nullable=enable` definidos en `Directory.Build.props`.
- Usar constructores primarios, tipos `sealed` por defecto en servicios/registros (`record`) y espacios de nombres acotados al archivo (`namespace ...;`).
- Generar identificadores únicamente con `Guid.CreateVersion7()` en minúsculas (`ToString("D")`).
- Representar fechas de negocio con `DateOnly` (`AAAA-MM-DD`) y marcas temporales de auditoría con `DateTimeOffset.UtcNow` (formato ISO UTC `Z`).
- Escribir identificadores C#, contratos `.proto` y nombres SQL en español siguiendo el Lenguaje Ubicuo (`DEC-05`, `DEC-06`) sin tildes ni `ñ` (`Anio`, `Contrasenia`, `Senal`, `Calificacion`).

## 2. Precisión financiera y control de flujo
- **Dinero y tasas:** representar dinero en `long` (centavos) y tasas en `long` (millonésimas). Aplicar `Math.Round(..., 0, MidpointRounding.AwayFromZero)` antes de convertir fracciones a `long` centavos. Nunca usar `float`, `double` ni mapear `decimal` en SQLite.
- **Cero excepciones de control de flujo:** los métodos de aplicación retornan `Resultado<T>` usando `Error.Funcional(codigo, mensaje)` o `Error.Tecnico(codigo, mensaje)`. Reservar las excepciones exclusivamente para fallos fatales o invariantes corruptas.
- **Idempotencia:** verificar `IUnidadDeTrabajo.YaProcesado(cmd.ComandoId, ct)` al inicio de todo comando mutador.

## 3. Persistencia SQLite, concurrencia y seguridad (`ADR-031`, `ADR-032`)
- **Fábrica única y aislamiento:** obtener conexiones únicamente de la fábrica de `SCRUM-80` con `00_pragmas.sql` (`WAL`, `synchronous = FULL`, `foreign_keys = ON`), **`Pooling=False`** en la cadena de conexión y propagación de contexto `ctx_sesion()` vía **`AsyncLocal`**.
- **Transacciones:** envolver toda escritura en `BEGIN IMMEDIATE … COMMIT` mediante `IUnidadDeTrabajo`. Nunca abrir transacciones paralelas ni conexiones fuera de la fábrica; los repositorios reciben la conexión y la transacción de `UnidadDeTrabajo`.
- **Dapper, reglas y disparadores (`ADR-034`, `ADR-035`):** un repositorio por raíz de agregado en `Repositorios/` con su SQL y los manejadores de tipo comunes; las decisiones de negocio viven en el dominio; los disparadores de clase I y II nunca se desactivan; todo rechazo de base se traduce por su código `E-…` mediante `ITraductorErrores` a `Error.Funcional`.
- **Inmutabilidad contable:** prohibido emitir `DELETE` físico sobre movimientos financieros, asientos o bitácora; corregir únicamente mediante reversos y contra-asientos.
- **Custodia, hashing y reportes:**
  - Contraseñas mediante `Konscious.Security.Cryptography.Argon2` (`$argon2id$`) únicamente en `SICAFIN.Infraestructura.Datos` (`ADR-033`).
  - Reportes PDF/Excel mediante `QuestPDF` y `ClosedXML` únicamente en `SICAFIN.Infraestructura.Reportes` (`ADR-033`).
  - Custodia de clave SQLite3 Multiple Ciphers vía DPAPI (`CurrentUser`, `ADR-031`) y validación de token opaco `sicafin-sesion` con expiración deslizante de 30 min configurable (`ADR-032`).
  - Respaldos mediante `SqliteConnection.BackupDatabase` hacia destino cifrado (`cipher=sqlcipher&legacy=4`) y comprobación de cabecera no-plaintext.
