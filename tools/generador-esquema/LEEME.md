# Generador reproducible del esquema SQLite (`U-02` / `SCRUM-156`)

Genera los artefactos SQLite versionados desde el diccionario de datos (`database/diccionario-datos-caja-ahorro.xlsx`) y las definiciones estructuradas en `tools/generador-esquema/definiciones/` (`ADR-038`). Utiliza exclusivamente biblioteca estándar de Python `3.13`.

## Uso

Regenerar los archivos SQL (`database/sqlite/01_tablas.sql`..`05_semilla.sql`), `schema_completo.sql`, `caja-inicial.db` y los artefactos de despliegue en `sqlite/`:

```powershell
python -I -X utf8 tools/generador-esquema/generar.py
```

Verificar en directorio temporal la paridad byte a byte de los `.sql` generados y la paridad estructural y de datos de `caja-inicial.db` sin exigir coincidencia binaria de marcas temporales en bitácora:

```powershell
python -I -X utf8 tools/generador-esquema/generar.py --verificar
```

## Fuente y estructura (`definiciones/`)

- `tablas_base.json`: definición tabular, restricciones y catálogo de índices validado contra `Tablas` y `Columnas (físico)` del diccionario `.xlsx`.
- `clase_i.json`: configuración declarativa de disparadores de **Clase I** (`no_delete`, `aud_*`, `solo_insercion`, `versionado` + `cierre_vigencia`, `corte_congelado`, `sin_solape`, `actor_sesion`). Nunca se editan a mano en `03_disparadores.sql`.
- `disparadores_especificos.json`: disparadores de **Clase II** y **Clase III** (con regla, clase y unidad propietaria). Para retirar un disparador de Clase III al trasladar su regla a `SICAFIN.Dominio`, la unidad propietaria lo retira de este archivo, ajusta pruebas equivalentes y ejecuta `generar.py`.
- `vistas.sql`: las `27` vistas operativas, contables y de control usando `reg_fecha_operativa` (`ADR-036`, cero `'now'`).
- `semilla.sql`: semilla inicial parametrizada más la apertura vigente de `reg_fecha_operativa`.
