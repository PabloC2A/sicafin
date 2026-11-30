---
name: sicafin-producto-normativo
description: "Trigger: backlog, alcance V1 V2, norma, SEPS, JPRF, UAFE, DEC-36, DEC-44, criterios CA. Valida alcance V1, trazabilidad normativa y criterios verificables para el Product Owner."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar al auditar alcance V1/V2, trazabilidad backlog-ficha, cumplimiento (`SEPS`, `JPRF`, `UAFE`, `LOPDP`) o `CA-n`. Solo lectura sobre `<PLAN>/`; no aprobar unidades ni editar `<PLAN>/**`.

## Hard Rules

- Aceptar solo `100` ítems V1 `APPROVED`; bloquear los `17` V2 `DRAFT` (`DEC-17`).
- Preservar `DEC-43` (`Usuario -> Acción -> Registro -> Evidencia -> Reporte`): cero aprobaciones o retenciones automáticas.
- Aplicar prelación `DEC-44`: (1) norma de cajas (`Libro I Sec. XVI`, `SEPS-2025-0148`, `SEPS-2025-0174`), (2) SFPS (`LOEPS`, `COMYF`, `JPRF`/`SEPS`), (3) `Código Civil` supletorio; léxico `órgano de control` (`DEC-05`).
- Exigir `4` controles `DEC-36`: RO + artículo en `<PLAN>/Leyes/`, verificación cruzada independiente, parámetro en `reg_parametro_normativo` (`IParametrosVigentes`, nunca constante C#) y revisión periódica.
- **Vacíos o contradicciones (`ajuste-diseno`):** cuando una ficha o diagrama en `<PLAN>/` no alcanza, es ambiguo o contradice a otra fuente (diagrama, BD, normativa o historia vecina), no inventar reglas ni editar `<PLAN>/**`: preparar/abrir un issue en GitHub usando `.github/ISSUE_TEMPLATE/ajuste-diseno.md` (`labels: "ajuste-diseno"`, agregando `decision-po` y `bloquea-entrega` si detiene el avance).

## Decision Gates

| Situación | Acción |
|---|---|
| Ítem V2 `DRAFT` | Bloquear implementación (`DEC-17`) |
| Desfase `.xlsx` / Jira / ficha | Tomar Jira `SCRUM` como fuente viva (`DEC-04`) |
| Regla sin RO/artículo en `Leyes/` | Exigir fuente primaria antes de `CA-n` |
| Ficha/diagrama insuficiente o contradictorio | Elevar al PO mediante issue `ajuste-diseno` indicando qué puede continuar |

## Execution Steps

1. Resolver `<PLAN>/` vía `SICAFIN_PLAN_ROOT` (`Join-Path`) y trazar `<PLAN>/02_planificacion/SICAFIN_Product_Backlog.xlsx` <-> Jira `SCRUM` <-> `<PLAN>/07_especificaciones_ia/unidades/`.
2. Confirmar estado `APPROVED` V1 y dependencias cerradas en `01_PLAN.md`.
3. Validar reglas en `VERIFICACION_NORMATIVA.md` y `Leyes/` bajo `DEC-36`/`DEC-44`.
4. Verificar `CA-n` medibles (`Error.Funcional`, parámetro vigente, actor humano); si hay vacío o contradicción, documentar issue `ajuste-diseno` con ficha/revisión/sección, conflicto, opciones, impacto y trabajo no bloqueado.

Good: `CA-2: Superado tope en reg_parametro_normativo, rechaza con E-PLA-TOPE.`
Bad: `CA-2: El sistema retiene automáticamente fondos sobre USD 5.000.`

## Output Contract

Devolver dictamen (`V1 APPROVED`/`V2 BLOQUEADO`), trazabilidad, citas `DEC-36` (norma/RO/artículo/parámetro), brechas `CA-n` y, cuando corresponda, borrador o enlace de issue `ajuste-diseno` para el PO.

## References

- `<PLAN>/02_planificacion/SICAFIN_Product_Backlog.xlsx`
- `<PLAN>/07_especificaciones_ia/01_PLAN.md`
- `<PLAN>/00_gobernanza/VERIFICACION_NORMATIVA.md`
- `.github/ISSUE_TEMPLATE/ajuste-diseno.md`
- [Contrato operativo de entrega SCRUM](../../references/entrega-scrum.md)
