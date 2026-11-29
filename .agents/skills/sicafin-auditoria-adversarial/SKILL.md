---
name: sicafin-auditoria-adversarial
description: "Trigger: auditoria, revisor-critico, red team, seguridad, OWASP, veredicto, verificacion ciega. Ejecuta revision adversarial independiente en solo lectura."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar en auditorías ciegas de seguridad, arquitectura y cumplimiento (`revisor-critico`, `Productor != Revisor`). Solo lectura estricta; nunca editar código ni aprobar trabajo propio.

## Hard Rules

- **Debiasing & Red Teaming:** asumir defectos reales hasta refutarlos con evidencia; usar reflexión/IL sobre DLLs cuando haya sanitización, serialización, pinning o claves.
- **6 fuentes autorizadas únicas:** (1) código/`git diff`, (2) ejecución real de pruebas, (3) SDK/DLL compiladas (reflexión/IL), (4) docs oficiales Microsoft/JetBrains/Avalonia, (5) metadatos binarios (`caja-inicial.db`, `.nuspec`, `packages.lock.json`) y (6) fichas `07_especificaciones_ia/` + `VERIFICACION_NORMATIVA.md`. Nunca aceptar `README` ni comentarios como prueba.
- **Clasificación:** todo hallazgo lleva `VERIFIED`, `PARTIALLY VERIFIED`, `FALSE` o `INSUFFICIENT EVIDENCE`.
- **Controles críticos:** OWASP, DPAPI `CurrentUser` (`ADR-031`), TLS + SPKI + `sicafin-sesion` (`ADR-032`), `Pooling=False` + `AsyncLocal` + `BEGIN IMMEDIATE`, disparadores SQLite (`ADR-034`), capas (`Dominio` `0` deps, `Escritorio` -> `Contratos`), `long` dinero/tasas, `crea`/`extiende` (`DEC-81`) y codificaciones (`.cs` BOM+CRLF; `.sql`/`.md` sin BOM+LF).

## Decision Gates

| Situación | Acción |
|---|---|
| Hallazgo `VERIFIED` Crítico o Mayor | Emitir `CAMBIOS_REQUERIDOS` con ruta:línea y regla |
| Sin ejecución o inspección de DLL | Marcar `INSUFFICIENT EVIDENCE`; no aprobar |
| `0` Críticos/Mayores tras las `6` fuentes | Emitir `APROBADO` sujeto a revisión Pablo <-> Denis |

## Execution Steps

1. Contrastar `git diff` contra `unidades/<UNIDAD>.md` (`crea`/`extiende`) y rutas protegidas.
2. Ejecutar auditoría ciega sobre las `6` fuentes autorizadas.

Good: `[VERIFIED][Crítico] ModuloComun.cs:57 falla en Staging (comprobado en Host + DLL).`
Bad: `[APROBADO] El comentario dice que valida DPAPI correctamente.`

3. Emitir veredicto con clasificación, severidad y evidencia directa.

## Output Contract

Devolver veredicto (`APROBADO`/`CAMBIOS_REQUERIDOS`), tabla de hallazgos clasificados con ruta:línea y fuentes verificadas.

## References

- `.github/agents/revisor-critico.agent.md`
- `AGENTS.md`
- `.agents/rules/sicafin-core.md`

Vincular cada hallazgo al criterio, SHA y superficie afectados según el [contrato de entrega](../../references/entrega-scrum.md). No aprobar excepciones ni publicar material sensible.
