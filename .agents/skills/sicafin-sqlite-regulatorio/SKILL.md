---
name: sicafin-sqlite-regulatorio
description: "Trigger: SQLite, database, esquema, disparador, semilla, caja-inicial, verificar_entrega, probar_esquema. Controla cambios regulados en database/sqlite/."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar solo con autorización del PO para editar `database/sqlite/` en orden `SCRUM-82 -> U-02 -> unidad consumidora` (o retiro clase III en ficha). Por defecto `database/**` es intocable.

## Hard Rules

- PR exige etiqueta `excepcion-scrum-82`, `excepcion-u-02` o `excepcion-scrum-<n>`, check `proteccion-datos`, pruebas antes/después y aprobación `@PabloC2A` (`CODEOWNERS`).
- Editar solo `01_tablas.sql`..`06_consultas_reportes_basicos.sql` en UTF-8 sin BOM + LF puro (`\n`); nunca editar `schema_completo.sql` ni `caja-inicial.db` a mano.
- Preservar `PRAGMA user_version = 3`, `application_id = 1129463873` y `auto_vacuum = 2` (`INCREMENTAL`).
- Mantener paridad `183/27/972/367/554/1109` (tablas/vistas/disparadores/índices/bitácora/semilla) con `diccionario-datos-caja-ahorro.xlsx`, `.drawio`, `AGENTS.md` y `LEEME.md`.

## Decision Gates

| Situación | Acción |
|---|---|
| Sin etiqueta `excepcion-*` o fuera de orden | Detenerse; no tocar `database/sqlite/` |
| Retiro de disparador clase III | Declarar en ficha y probar dominio + esquema antes/después |
| Falla `verificar_entrega.py` o `Rxx` | Corregir `.sql` fuente y reconstruir desde cero |

## Execution Steps

1. Editar `01_tablas.sql`..`06_consultas_reportes_basicos.sql` con UTF-8 sin BOM + LF.

Good: Ajustar `03_disparadores.sql` (LF) y regenerar con `construir_base.py`.
Bad: Abrir `caja-inicial.db` y modificar tablas o vistas a mano.

2. Reconstruir: `python -I -X utf8 database/sqlite/pruebas/construir_base.py`.
3. Verificar paridad: `python -I -X utf8 database/sqlite/pruebas/verificar_entrega.py`.
4. Verificar regresiones `R01..R08`: `python -I -X utf8 database/sqlite/pruebas/probar_esquema.py`.

## Output Contract

Devolver `.sql` modificados, SHA-256 de `schema_completo.sql` y `caja-inicial.db`, salidas de los `3` scripts Python y etiqueta `excepcion-*`.

## References

- `database/sqlite/LEEME.md`
- `database/sqlite/pruebas/construir_base.py`
- `database/sqlite/pruebas/verificar_entrega.py`
- `database/sqlite/pruebas/probar_esquema.py`
