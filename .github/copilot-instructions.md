# Instrucciones Globales de SICAFIN para GitHub Copilot

`AGENTS.md` es la fuente canónica (`../Planificacion/` contiene diseño y normativa). Este adaptador resume fuentes, invariantes y recursos Copilot.

## Jerarquía de 6 fuentes (anti-obsolescencia)
1. `AGENTS.md` y gobernanza (`../Planificacion/00_gobernanza/DECISIONES.md`, `ADR.md`, `VERIFICACION_NORMATIVA.md`).
2. Ficha `APPROVED` (`../Planificacion/07_especificaciones_ia/`: `01_PLAN.md`, `00_ESPECIFICACION_GENERAL.md`, `unidades/`; V2 `DRAFT` excluido).
3. Esquema SQLite (`database/sqlite/*.sql`, `caja-inicial.db`: `181` tablas `STRICT`, `954` disparadores).
4. Contratos `.proto` (`src/SICAFIN.Contratos/`), `Directory.*.props`, `SICAFIN.slnx`, `docs/LICENCIAS_TERCEROS.md`.
5. Código, pruebas (`src/`, `tests/`) y `.agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1`.
6. Normativa (`../Planificacion/Leyes/`, prelación `DEC-44` y controles `DEC-36`).

## Invariantes duros
- **`DEC-43`:** `Usuario → Acción → Registro → Evidencia → Reporte`; cero decisiones autónomas.
- **.NET 10 / C# 14:** `TreatWarningsAsErrors=true`, `Nullable=enable`; `Dominio` 0 deps; `Escritorio` solo `Contratos` (`DEC-78`, PDF/Excel en servidor).
- **Datos:** `long` centavos y millonésimas (`AwayFromZero`), `Guid.CreateVersion7()`, `Resultado<T>`, cero `DELETE` físico, `DEC-06` y `DEC-81`.
- **SQLite/TLS:** único acceso desde `Servicio` (`SQLite3MC`, `Pooling=False`, `AsyncLocal` `ctx_sesion()`, `BEGIN IMMEDIATE`), DPAPI (`ADR-031`), `sicafin-sesion` `5443` (`ADR-032`).
- **EGM:** rutas protegidas (`CODEOWNERS` `@PabloC2A`, `proteccion-datos`), `MAX_RETRIES = 2`, `Productor ≠ Revisor` (**Pablo Criollo ↔ Denis Ruiz**).

## Recursos Copilot
- **`.github/agents/`:** `producto`, `normativo`, `arquitecto`, `backend`, `sqlite-datos`, `frontend`, `qa`, `devops-release`, `revisor-critico`.
- **`.github/instructions/`:** `backend-dotnet`, `frontend-avalonia`, `sqlite-esquema`, `pruebas-xunit`.
- **`.github/prompts/`:** `refinar-unidad`, `implementar-unidad`, `verificar-compuerta`, `auditar-pr`, `preparar-release-pr`.
