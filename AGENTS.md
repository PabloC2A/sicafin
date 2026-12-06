# AGENTS.md · Constitución Técnica de SICAFIN

Fuente única (**Antigravity**, **Claude Code**, **Codex**, **Copilot**) para **SICAFIN** (cajas de ahorro y comunales del Ecuador). Planificación en `<PLAN>/` (`SICAFIN_PLAN_ROOT`).

## 1. Invariantes

- **Persona decide (`DEC-43`):** `Usuario → Acción → Registro → Evidencia → Reporte`; sin aprobaciones automáticas, retenciones autónomas, interpretación jurídica ni conexión SEPS/UAFE/SRI.
- **Normativa (`DEC-44`, `DEC-36`):** prelación (1) JPRF Libro I Sec. XVI / `SEPS-2025-0148` / `SEPS-2025-0174`, (2) SFPS (`LOEPS`/`COMYF`), (3) Código Civil. Umbrales/tasas vía `IParametrosVigentes` (`reg_parametro_normativo`), nunca constantes C#. **Órgano de control** y 4 controles IA.
- **Idioma (`DEC-05`, `DEC-06`, `§26`, `§29`):** identificadores C#, `.proto`, SQLite sin tildes ni `ñ` (`Anio`, `Contrasenia`, `Senal`); UI/docs en español ecuatoriano en presente (`§29`), corrigiendo en el lugar (`§26`).
- **Arquitectura (.NET 10 LTS / C# 14, `ADR-034`, `DEC-78`):** `AnalysisLevel=10.0`, `TreatWarningsAsErrors=true`, `Nullable=enable`. `Dominio` 0 deps; `Escritorio` (Avalonia, FluentAvalonia, `CommunityToolkit.Mvvm`, `Grpc.Net.Client`) solo referencia `Contratos` (prohíbe `Reportes`, `Datos`, `Dominio`). `Argon2` (`$argon2id$`) solo en `Datos`; `QuestPDF`/`ClosedXML` solo en `Reportes` vía gRPC/TLS `5443`.
- **Patrón (`U-01`):** comandos de escritura usan `EjecutorComandoIdempotente.EjecutarParaServicio` + `RespuestaAplicacion<T>`; pantallas de escritura heredan de `PantallaEscrituraViewModel` (`CatalogoPantallas`, `IPantalla`); nuevos `.proto` con UI exponen RPCs `Consultar*`.
- **Dinero, identidad y errores:** montos `long` centavos, tasas `long` millonésimas (`MidpointRounding.AwayFromZero`; sin `float`, `double`, persistir `decimal`). PK `Guid.CreateVersion7()` minúsculas, `DateOnly`, UTC `Z`. Sin `DELETE` físico financiero (reversos). Retornar `Resultado<T>` (`Error.Funcional`/`Error.Tecnico`), sin excepciones de flujo.
- **SQLite3MC y seguridad (`ADR-031`, `ADR-032`, `ADR-035`):** solo `Servicio` abre `caja.db`. `Pooling=False`, `AsyncLocal` en `ctx_sesion()`, `00_pragmas.sql`, Dapper, `BEGIN IMMEDIATE` (`IUnidadDeTrabajo`), `ITraductorErrores` (`E-…`). `ADR-031`: DPAPI `CurrentUser`, 2 custodios, `PRAGMA rekey`, `BackupDatabase` cifrado (sin nube V1). `ADR-032`: `sicafin-sesion` 30 min, revocación inmediata, TLS CA interna + *pinning* SPKI.
- **Alcance y gobierno:** solo V1 `APPROVED` (`100` Jira, `15` sprints; V2 `17` `DRAFT` excluidas). `DEC-81` (`crea`/`extiende`), `DEC-88` (`packages.lock.json`, `Directory.Packages.props`, `LICENCIAS_TERCEROS.md`), **Productor ≠ Revisor** (Pablo ↔ Denis; PO Pablo Criollo), **`MAX_RETRIES = 2`**.
- **PR, issues, Jira (`SCRUM`) y `CODEOWNERS` (`D2`):** PR contra `master` con `.github/PULL_REQUEST_TEMPLATE.md`, revisión cruzada (`PabloC2A` ↔ `RDenis19`, co-owners `D2`), `Closes #<n>` (`gh issue list --state open`). Verificar `gh pr list --state open` antes de borrar ramas. En Jira (`Atlassian`), no cerrar alcance parcial.
- **Rutas protegidas, excepción y secretos:** no editar `database/**` (`master`: PR, `@PabloC2A`, `proteccion-datos`), `docs/LICENCIAS_TERCEROS.md`, `packages.lock.json`, `Directory.Packages.props`, `00_gobernanza/**`..`10_producto/**`, `Leyes/**`. **Excepción (`SCRUM-147`, `ADR-033`):** `Directory.Packages.props` y `packages.lock.json` permiten `QuestPDF` y `ClosedXML` (en `LICENCIAS_TERCEROS.md`, con fijación transitiva en `Directory.Packages.props` y **cero `<PackageReference>` directos o `using SixLabors.*` en código**). Prohibido leer/editar secretos (`.env*`, `*.key`, `*.pfx`, `*.pem`, `*.p12`).

## 2. Modelo físico SQLite (`database/sqlite/`)

Contrato vigente: **183** tablas `STRICT` (**24** `WITHOUT ROWID`), **27** vistas, **972** disparadores, **368** índices explícitos, **629** eventos iniciales de bitácora y **1259** filas semilla (`user_version = 4`, `DEC-101`, Issues `#61`/`#64`).

## 3. Política anti-obsolescencia (6 fuentes)

(1) repo vivo: código, pruebas, esquema y CI; (2) SDK y herramientas instaladas; (3) documentación oficial (`Context7`, Microsoft Learn, JetBrains), (4) `<PLAN>/`, (5) Jira (`SCRUM`), (6) CI (`gh`) / SonarQube con rama y fecha real. Prohibido citar APIs viejas (`dotnet test --filter`, `EF Core`).

## 4. Comandos canónicos (Windows / PowerShell)

```powershell
dotnet restore SICAFIN.slnx --locked-mode
dotnet build SICAFIN.slnx -warnaserror
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=<UNIDAD>"
dotnet test --project tests/SICAFIN.Pruebas -- --filter-not-trait "Categoria=Carga"
dotnet format SICAFIN.slnx --verify-no-changes
python -I -X utf8 database/sqlite/pruebas/verificar_entrega.py
python -I -X utf8 database/sqlite/pruebas/probar_esquema.py
.agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1
```

## 5. Enrutamiento SDLC (7 fases · 9 roles · 8 skills + `uml-engineering`)

| Fase | Rol(es) | Skill(s) |
|---|---|---|
| 1. Descubrimiento/Normativa | `producto`, `normativo` | `sicafin-producto-normativo` |
| 2. Diseño/Arquitectura | `arquitecto` | `uml-engineering`, `sicafin-implementacion` |
| 3. Backend .NET | `backend` | `sicafin-dotnet-hardening`, `sicafin-implementacion` |
| 3. Base de datos SQLite | `sqlite-datos` | `sicafin-sqlite-regulatorio` |
| 4. Frontend Avalonia | `frontend` | `sicafin-frontend-avalonia`, `sicafin-implementacion` |
| 5. QA/Pruebas | `qa` | `sicafin-qa-pruebas` |
| 6. Seguridad/Revisión | `revisor-critico` | `sicafin-auditoria-adversarial` |
| 7. CI/CD y Operación LAN | `devops-release` | `sicafin-devops-operacion` |

## 6. Matriz MCP y flujo de entrega

`Context7` · `CodeGraph` / `Rider MCP` · `Atlassian` (`SCRUM`) · `SonarQube` · `gh` → [herramientas-mcp.md](.agents/references/herramientas-mcp.md). Entrada SCRUM: [entrega-scrum.md](.agents/references/entrega-scrum.md); `<PLAN>/` vía `SICAFIN_PLAN_ROOT`.
