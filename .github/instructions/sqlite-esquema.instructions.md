---
applyTo: "database/sqlite/**/*.sql"
---

# Estándares de Esquema SQLite Regulatorio — SICAFIN

Complementa `AGENTS.md` y sigue `.agents/skills/sicafin-sqlite-regulatorio/SKILL.md` al inspeccionar o intervenir `database/sqlite/**/*.sql`.

## Protección obligatoria y cadena de excepciones
- `database/**` está protegida por `.github/CODEOWNERS` (`@PabloC2A`), protección de `master` y el trabajo `proteccion-datos` en `.github/workflows/ci.yml`.
- **Sin excepción aprobada, solo lectura.** Toda modificación sigue estrictamente el orden `SCRUM-82` → `U-02` → unidades consumidoras, con etiqueta `excepcion-scrum-82`, `excepcion-u-02` o `excepcion-scrum-<n>` en el PR y aprobación obligatoria del PO.

## Invariantes del modelo físico
- Mantener codificación **UTF-8 sin BOM** y fin de línea **LF (`\n`)** conforme a `.gitattributes`.
- Respetar tablas `STRICT` (`181`, incluidas `24` `WITHOUT ROWID`), `27` vistas, `358` índices explícitos y `954` disparadores (`00_pragmas.sql`, funciones `sha256()` y `ctx_sesion()`).
- **Disparadores (`ADR-034`):** clases I y II nunca se desactivan ni suprimen; el retiro controlado de un disparador de clase III exige declaración en la ficha propietaria y trazabilidad en la unidad.
- **Idioma SQL (`DEC-06`):** identificadores en español del Lenguaje Ubicuo sin tildes ni `ñ`; prohibido `DELETE` físico en tablas financieras/contables.
- **Verificación obligatoria antes y después:** ejecutar `python -I -X utf8 database/sqlite/pruebas/verificar_entrega.py` y `python -I -X utf8 database/sqlite/pruebas/probar_esquema.py`.
