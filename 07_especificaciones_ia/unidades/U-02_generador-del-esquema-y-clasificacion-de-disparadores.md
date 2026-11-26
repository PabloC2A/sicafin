# U-02 · Generador del esquema, clasificación de disparadores y fecha operativa

| | |
|---|---|
| Clave Jira | [`SCRUM-156`](https://utpl-team-i5tlvmcv.atlassian.net/browse/SCRUM-156) (épica `SCRUM-6`, Sprint 2, `V1`) |
| Ciclo de vida | APPROVED (Excepción controlada del PO sobre `03_datos/`, igual que `SCRUM-82`) |
| Estado | **Bloqueante de Sprint 2: se cierra y acepta por el PO antes de iniciar `SCRUM-37` y `SCRUM-83`** |
| Tipo | Tarea técnica habilitante del esquema (`ADR-034`, `ADR-036`, `ADR-038`) |
| Sprint · puntos · prioridad | 2 · 13 · Highest |

## Objetivo

Dejar el esquema SQLite en la forma que exigen los ADR de la replanificación, después de que `SCRUM-82` cierre sus hallazgos: un generador versionado produce el esquema desde el diccionario de datos, cada disparador queda clasificado (clase I, II o III), cada regla de clase III tiene una unidad responsable de trasladarla al dominio con pruebas y retirar su disparador en el mismo cambio, todo `RAISE` que permanece comienza con su código estable y la caja tiene una fecha operativa que reemplaza al reloj en las vistas de corte.

## Condiciones obligatorias de la excepción controlada (Product Owner)

1. **Precondición estricta de Sprint 2:** `U-02` empieza cuando `SCRUM-82` está aceptada y se cierra y acepta por Pablo Criollo antes de iniciar `SCRUM-37`, `SCRUM-81` y `SCRUM-83`.
2. **Equivalencia del esquema:** el esquema que produce el generador es idéntico al versionado al cierre de `SCRUM-82`, salvo los cambios que exigen los criterios de esta unidad; la diferencia se revisa en el PR.
3. **Segregación y control GitHub:** PR sobre rama principal protegida, revisado por un agente distinto del productor, con aprobación obligatoria de `@PabloC2A` vía `.github/CODEOWNERS` (`03_datos/**`), trabajo `proteccion-datos` en CI y etiqueta `excepcion-u-02`.

## Archivos permitidos por rol

**Software Architect / Data Architect**

- `tools/generador-esquema/generar.py` · **crea**
- `tools/generador-esquema/LEEME.md` · **crea**
- `03_datos/modelo-fisico-sqlite/01_tablas.sql` a `05_semilla.sql` · **extiende** (salida del generador)
- `03_datos/modelo-fisico-sqlite/06_consultas_reportes_basicos.sql` · **extiende**
- `03_datos/modelo-fisico-sqlite/LEEME.md` · **extiende** (clasificación de disparadores y fecha operativa)
- `03_datos/modelo-fisico-sqlite/schema_completo.sql` y `caja-inicial.db` · **extiende**
- `.github/workflows/ci.yml` (solo el trabajo `esquema-generado`) · **extiende** (lo crea U-00)

**QA Engineer / Revisor independiente**

- `03_datos/modelo-fisico-sqlite/pruebas/probar_esquema.py` · **extiende** (lo crea `SCRUM-82`)

## Criterios de aceptación

- **CA-1 (Generador del esquema · `ADR-038`).** `tools/generador-esquema/generar.py` produce `01_tablas.sql` a `05_semilla.sql` desde el diccionario de datos; los disparadores de clase I (bitácora encadenada, no borrado, solo inserción, versionado, vigencias sin solape y vínculo actor-sesión) se generan y nunca se editan a mano. El trabajo `esquema-generado` de CI regenera el esquema y falla si difiere del versionado.
- **CA-2 (Clasificación de disparadores · `ADR-034`).** Cada disparador consta clasificado en clase I, II o III en el `LEEME.md` del modelo físico. Los de clase I y II permanecen. Para cada disparador de clase III, registrar su regla, la unidad propietaria y los casos de aceptación equivalentes. La unidad propietaria retira el disparador de la fuente del generador y regenera el esquema cuando incorpora la regla de dominio, con PR controlado, revisión independiente, pruebas equivalentes y aprobación del Product Owner. Hasta ese cambio el disparador sigue activo.
- **CA-3 (Códigos en los rechazos · `ADR-034`).** Todo `RAISE` que permanece comienza con su código estable (`'E-…: mensaje'`); `probar_esquema.py` falla si encuentra un `RAISE` sin código.
- **CA-4 (Fecha operativa · `ADR-036`).** El esquema persiste la fecha operativa de la caja (entidad `FECHA_OPERATIVA` del modelo lógico) y ninguna vista ni consulta de `04_vistas.sql` y `06_consultas_reportes_basicos.sql` usa `'now'` ni un desplazamiento horario fijo; `v_gob_requisitos_pendientes`, `v_rep_vencimiento`, `v_reg_parametro_vigente` y `v_pla_tope_resu` leen la fecha operativa.
- **CA-5 (Sin regresión).** Las pruebas `T01` a `T11` de `SCRUM-82` siguen en verde sobre la base regenerada, con `PRAGMA integrity_check = ok`, `PRAGMA foreign_key_check` vacío y `v_aud_cadena_rota` vacía.

- **CA-6 (Contrato del núcleo financiero).** La base generada prepara el contrato de la sección 7 de [Diseño objetivo del núcleo financiero](../../01_diagramas/NUCLEO_FINANCIERO.md). Incluye turno según efecto en efectivo, referencia única de aprobación, intención inmutable, estado de fecha operativa y huella de intención del comando. Las pruebas preservan las restricciones de asiento, cubren registros previos y verifican regeneración reproducible. Las unidades consumidoras prueban los flujos completos.

## Trabajo por rol

1. **Software Architect / Data Architect.** Construir el generador, regenerar el esquema, clasificar los disparadores, agregar los códigos, la fecha operativa y el trabajo de CI.
2. **QA Engineer / Revisor independiente.** Extender `probar_esquema.py` con las comprobaciones de `CA-3` a `CA-5` y emitir la revisión independiente previa a la aceptación del Product Owner.

## Depende de o invoca

U-00, SCRUM-82
