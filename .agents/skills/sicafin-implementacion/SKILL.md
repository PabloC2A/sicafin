---
name: sicafin-implementacion
description: "Trigger: implementar unidad, SCRUM-, U-00, U-01, crea extiende, IModuloServicio, orquestar. Orquesta unidades APPROVED respetando contratos, crea/extiende y EGM."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Activar al implementar una unidad V1 `APPROVED` de `<PLAN>/07_especificaciones_ia/unidades/` usando `SICAFIN_PLAN_ROOT`. Excluir V2 `DRAFT` y piloto humano (`SCRUM-88`).

## Hard Rules

- Confirmar `APPROVED` y dependencias en `<PLAN>/07_especificaciones_ia/01_PLAN.md`.
- Respetar `crea` vs `extiende` por rol (`DEC-81`) en `SICAFIN.slnx` sin alterar código previo.
- Registrar módulos gRPC vía `IModuloServicio` (`RegistroServicios.cs`); nunca editar `Program.cs` ni `RegistroServicios.cs`.
- Prohibido editar `database/**`, `docs/LICENCIAS_TERCEROS.md` o `<PLAN>/**`.
- Ante vacíos o contradicciones de diseño en ficha o diagramas, no improvisar: abrir issue con `.github/ISSUE_TEMPLATE/ajuste-diseno.md` y escalar al PO.
- Cumplir `Productor != Revisor` y circuito `MAX_RETRIES = 2`.

## Decision Gates

| Situación | Acción |
|---|---|
| Vacío o contradicción entre ficha, diagrama y código | Abrir issue `ajuste-diseno` y detener solo el tramo afectado |
| `extiende` rompe firma o choca con SQLite | Detener y reportar ambigüedad / `ajuste-diseno` |
| Falta contrato en `src/SICAFIN.Contratos/` | Ejecutar `arquitecto` (`.proto`) primero |
| `2` fallos seguidos en misma causa | Aplicar `MAX_RETRIES = 2` y escalar |

## Execution Steps

1. Resolver `<PLAN>/` (`SICAFIN_PLAN_ROOT`), worktree, `Engram` y `CodeGraph` según [entrega-scrum.md](../../references/entrega-scrum.md) y [flujo SCRUM](../../../docs/agentes/FLUJO-ENTREGA-SCRUM.md).
2. Leer `00_ESPECIFICACION_GENERAL.md`, `unidades/<UNIDAD>.md`, `<PLAN>/01_diagramas/` citados y `database/sqlite/`.
3. Definir `.proto` (`arquitecto`) en `SICAFIN.Contratos` y correr `Categoria=Arquitectura`.
4. Ejecutar `qa` (`CA-n` en `BaseDePrueba`), `backend` y `frontend`.

Good: Crear `ModuloCredito : IModuloServicio` en `src/SICAFIN.Servicio/Modulos/`.
Bad: Editar `Program.cs` o `RegistroServicios.cs` para cablear un módulo.

5. Validar `dotnet restore --locked-mode`, `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `Historia=<UNIDAD>` y `Categoria=Arquitectura`.
6. Pasar diff a `revisor-critico` (`APROBADO`), publicar PR con revisión cruzada (`PabloC2A` <-> `RDenis19`) y actualizar Jira ([traspaso Jira](../../../docs/agentes/TRASPASO-JIRA.md)).

## Output Contract

Devolver archivos `crea`/`extiende`, salidas de build/pruebas, veredicto `revisor-critico` y enlace o texto pendiente de Jira.

## References

- `<PLAN>/07_especificaciones_ia/01_PLAN.md`
- `src/SICAFIN.Servicio/Host/IModuloServicio.cs`
- `.agents/rules/sicafin-core.md`
- `AGENTS.md`
- [Contrato operativo de entrega SCRUM](../../references/entrega-scrum.md)
- [Flujo común de entrega SCRUM](../../../docs/agentes/FLUJO-ENTREGA-SCRUM.md)
- [Preparación por equipo](../../../docs/agentes/PREPARACION.md)
- [Traspaso Jira](../../../docs/agentes/TRASPASO-JIRA.md)
