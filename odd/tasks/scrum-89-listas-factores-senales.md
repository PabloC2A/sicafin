# SCRUM-89 · CU-D11.6 Maintain control lists, risk factors and alert signals

Branch `feat/scrum-89-listas-factores-senales` (from `76df548e`). Delivery: `ask-on-risk`. Test-first; runner: `dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=SCRUM-89"`.
Sources: unit sheet SCRUM-89, `SD-D11.6`, class pages "Prevención de lavado de activos" and "Aplicación · Prevención de lavado".

## Specs

- S1. "El oficial elige qué mantiene: una lista de control, un factor de la matriz de riesgo o una señal de alerta. El sistema registra el elemento." Operation `ServicioMantenerListasFactoresYSenalesDeAlerta.Mantener`, one unit of work. Only creation is modeled: no update, delete or retire.
- S2. Control list: `fuente` (1..200), `fechaVersion`.
- S3. Risk factor: `dimension` (`CONTRAPARTE`, `PRODUCTO`, `CANAL`, `GEOGRAFIA`), `descripcion` (1..2000), `peso` (`Tasa`, millionths), `metodologiaVersion` (>= 0).
- S4. Alert signal: `codigo` (1..200), `descripcion` (1..2000), `tipologia` (1..2000).
- S5. Role `OFICIAL_CUMPLIMIENTO` with permission `d11.mantener_listas_factores_y_senales_de_alerta`; actor comes from `ISesion`.
- S6. CA-2: "Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada." Same id with different data is rejected.
- S7. CA-3: "La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía)."
- S8. gRPC method in `D11/PrevencionDeLavado.proto`, adapter only validates syntax and delegates; module discovered by U-01 (no `Program.cs` change). No schema change.

Assumptions (not in the sources, reversible):
- A1. An existing signal `codigo` is rejected (seeded codes act as identifiers; the schema has no unique index).
- A2. `peso` must be greater than zero and fit the column limit (999999999).
- A3. Lists and factors have no uniqueness rule.

Decisions by the PO (2026-12-03): SCRUM-89 goes before SCRUM-44, so this unit creates the shared D11 files that its sheet marks as "extiende"; ports and child classes get their own files.
Out of scope: `PantallaCumplimiento` (Denis Ruiz), `ListaControl.consultar` (SCRUM-44), risk profile calculation.

## Tasks

- T1 (S2-S4, S8) contract and domain with unit tests · inline · done
- T2 (S1, S5-S7) application service, ports, repositories, gRPC module · inline · done
- T3 (S1-S7) acceptance tests by criterion · delegated (qa) · done
- T4 gate and independent review · delegated (revisor-critico) · done

## Log

- L1. User request (2026-12-03): "realiza la implementación de la ficha SCRUM-44 [...] usa tu propio worktree usa herramientas de cli de .net 10, rider [...] prefiero codigo de calidad. delega a agentes tareas simples. [...] debes de usar codegraph al 100%". Asked how to compute the risk level, the user chose "Primero SCRUM-89".
- L2. Baseline on `76df548e`: 678 tests, 672 pass, 5 fail, 1 skipped (before any change).
- L3. Open for SCRUM-44: no formula or thresholds for BAJO/MEDIO/ALTO exist; SCRUM-89 does not define them.
- L4. Branch rebased on PR 72 (`refactor/calidad-observabilidad-capas-solid`) to reuse `EjecutorComandoIdempotente`; PR 72 must merge first.
- L5. Review finding M1: the executor returned a stored result before authorizing. Fixed with an optional `autorizar` delegate that runs inside the transaction before any replay. Also: UUIDv7 command id, gender-neutral messages, closed element hierarchy. Replay test observed failing without the fix. Recheck: resolved.
- L6. Gate: restore locked, build with 0 warnings, format clean, SCRUM-89 42/42. Full suite 735: 730 pass, 1 skipped, 4 fail (`Nucleo.ServidorGrpcPruebas`, local TLS, present before this change). Domain tests were written together with the code (no RED observed there).
- L7. Pending outside this unit: no seed grants `d11.mantener_listas_factores_y_senales_de_alerta` to `OFICIAL_CUMPLIMIENTO`; `PantallaCumplimiento` (Denis Ruiz); record the order inversion in governance.
- Risk: item 2 (authorization) and item 3 (shared executor).
