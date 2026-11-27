# sqlite/ · Artefactos de despliegue de la base

Esta carpeta contiene únicamente artefactos de despliegue **generados** desde la fuente única del esquema en `database/sqlite/` y `tools/generador-esquema/generar.py` (`U-00 CA-3`, `U-02 CA-1`). Nada de esta carpeta se edita a mano: todo cambio de esquema se realiza en `database/` (con aprobación de `@PabloC2A`) y se regenera con `python -I -X utf8 tools/generador-esquema/generar.py`.

Contiene `00_pragmas.sql`, `schema_completo.sql`, `caja-inicial.db`, `manifiesto.json` y `catalogo_disparadores.json` (`U-02` / `SCRUM-156`; el empaquetado de actualizaciones lo incorpora `SCRUM-140`).
