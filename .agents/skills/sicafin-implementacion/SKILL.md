---
name: sicafin-implementacion
description: "Trigger: implementar unidad, SCRUM-, U-00, U-01, crea extiende, IModuloServicio, orquestar. Orquesta unidades APPROVED respetando contratos, crea/extiende y EGM."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Activar al implementar una unidad V1 `APPROVED` de `<PLAN>/07_especificaciones_ia/unidades/`. Excluir V2 `DRAFT` y piloto humano (`SCRUM-88`).

## Hard Rules

- Confirmar `APPROVED` y dependencias en `<PLAN>/07_especificaciones_ia/01_PLAN.md`.
- Respetar `crea` vs `extiende` por rol (`DEC-81`) en `SICAFIN.slnx` sin alterar código previo.
- Registrar módulos gRPC vía `IModuloServicio` (`RegistroServicios.cs`); nunca editar `Program.cs` ni `RegistroServicios.cs`.
- Prohibido editar `database/**`, `docs/LICENCIAS_TERCEROS.md` o `<PLAN>/**`.
- Cumplir `Productor != Revisor` y circuito `MAX_RETRIES = 2`.

## Decision Gates

| Situación | Acción |
|---|---|
| `extiende` rompe firma o choca con SQLite | Detener y reportar ambigüedad |
| Falta contrato en `src/SICAFIN.Contratos/` | Ejecutar `arquitecto` (`.proto`) primero |
| `2` fallos seguidos en misma causa | Aplicar `MAX_RETRIES = 2` y escalar |

## Execution Steps

1. Leer `00_ESPECIFICACION_GENERAL.md`, `unidades/<UNIDAD>.md`, `<PLAN>/01_diagramas/` citados y `database/sqlite/`.
2. Definir `.proto` (`arquitecto`) en `SICAFIN.Contratos` y correr `Categoria=Arquitectura`.
3. Ejecutar en paralelo `qa` (`CA-n` en copia de `caja-inicial.db`), `backend` y `frontend`.

Good: Crear `ModuloCredito : IModuloServicio` en `src/SICAFIN.Servicio/Modulos/`.
Bad: Editar `Program.cs` o `RegistroServicios.cs` para cablear un módulo.

4. Validar `dotnet restore --locked-mode`, `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `Historia=<UNIDAD>` y `Categoria=Arquitectura`.
5. Pasar diff a `revisor-critico` (`APROBADO`), revisión cruzada (Pablo <-> Denis) y PO.

## Output Contract

Devolver archivos `crea`/`extiende`, salidas de build/pruebas y veredicto `revisor-critico`.

## References

- `<PLAN>/07_especificaciones_ia/01_PLAN.md`
- `src/SICAFIN.Servicio/Host/IModuloServicio.cs`
- `.agents/rules/sicafin-core.md`
- `AGENTS.md`

Antes de escribir, resolver ficha, páginas de diagramas, worktree, Engram y CodeGraph mediante el [contrato de entrega](../../references/entrega-scrum.md).
