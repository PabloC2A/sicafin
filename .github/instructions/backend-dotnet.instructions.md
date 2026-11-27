---
applyTo: "src/**/*.cs"
---

# Estándares Backend .NET 10 y C# 14 — SICAFIN

Complementa `AGENTS.md` y sigue `.agents/skills/sicafin-dotnet-hardening/SKILL.md` (y `.agents/skills/sicafin-implementacion/SKILL.md`) para todo código bajo `src/`.

## Invariantes de compilación, dinero y dominio
- Cumplir `AnalysisLevel=10.0`, `TreatWarningsAsErrors=true`, `Nullable=enable`, constructores primarios, tipos `sealed` por defecto y `namespace ...;` acotado al archivo.
- **Identidad y fechas:** `Guid.CreateVersion7()` en minúsculas (`ToString("D")`), `DateOnly` (`AAAA-MM-DD`) y `DateTimeOffset.UtcNow` (`Z`).
- **Dinero y tasas:** `long` centavos y `long` millonésimas con `Math.Round(..., 0, MidpointRounding.AwayFromZero)` antes de convertir; prohibido `float`, `double` y persistir `decimal`.
- **Lenguaje Ubicuo (`DEC-06`):** identificadores C#, `.proto` y SQL en español sin tildes ni `ñ` (`Anio`, `Contrasenia`, `Senal`); textos visibles en español ecuatoriano completo.
- **Errores e idempotencia:** retornar `Resultado<T>` (`Error.Funcional` / `Error.Tecnico`); prohibido usar excepciones para control de flujo. Validar `IUnidadDeTrabajo.YaProcesado(cmd.ComandoId, ct)` en comandos mutadores.

## Persistencia SQLite, seguridad y fronteras
- **Desacoplamiento:** `SICAFIN.Dominio` tiene 0 dependencias externas; `Argon2` (`$argon2id$`) solo en `Datos`; `QuestPDF` y `ClosedXML` solo en `Reportes` (`ADR-033`); reglas de negocio en el dominio (`ADR-034`).
- **Conexión y transacciones:** fábrica única (`SCRUM-80`) con `00_pragmas.sql`, `Pooling=False`, `AsyncLocal` en `ctx_sesion()` y escrituras en `BEGIN IMMEDIATE … COMMIT`. Repositorios Dapper por raíz de agregado en `Repositorios/` (`ADR-035`).
- **Disparadores e inmutabilidad:** prohibido `DELETE` físico financiero/contable; traducir todo rechazo SQLite por código `E-…` en `ITraductorErrores`.
- **Custodia y respaldos:** clave SQLite3MC vía DPAPI `CurrentUser` (`ADR-031`), sesión gRPC `sicafin-sesion` (`ADR-032`) y respaldos `SqliteConnection.BackupDatabase` (`cipher=sqlcipher&legacy=4`).
