# SCRUM-82 · Cerrar los hallazgos que el probador permite

| | |
|---|---|
| Ciclo de vida | APPROVED (Excepción controlada del PO sobre `03_datos/`) |
| Estado | **Bloqueante de Sprint 2: se cierra y acepta por el PO antes de iniciar `SCRUM-37` y `SCRUM-83`** |
| Tipo | Tarea técnica habilitante del esquema definitivo |
| Sprint · puntos · prioridad | 2 · 5 · Highest |

## Objetivo

Ejecutar, **cerrar y aceptar antes de iniciar `SCRUM-37`** (y antes de `SCRUM-83`) la incorporación controlada del **esquema definitivo** del modelo físico SQLite (`03_datos/modelo-fisico-sqlite/`), cubriendo todo el alcance de esquema y semilla: consolidación de invariantes de ahorro e idempotencia (`CA-1` a `CA-4`), disparadores `BEFORE INSERT` en estados finales (`CA-5`), `R-05` por origen (`CA-6`), `con_matriz_contable.segmento_id` nullable (`CA-7`), vista `v_con_saldo_cuenta_corte` sin asientos `CIERRE` (`CA-8`), tasa máxima BCE sin fallo por `NULL` más siembra de `cre_tasa_maxima` (`CA-9`), exclusión de `hash_clave` y PII de `aud_bitacora_auditoria` más ampliación de `aud_incidente_seguridad` a los cuatro destinatarios LOPDP y excepción Art. 43 (`CA-10`), FK paramétrica de `reg_grupo_caja.regimen_prevencion` hacia `reg_norma` con `JPRF-T-2025-0158` (vigente desde `2025-07-29`) asignada al grupo 3 (`DEC-91`), siembra de `JPRFM-2026-052-F`, `SEPS-IGT-INR-INGINT-2021-0038`, `SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345` y `SEPS-IGT-2025-0100`, coherencia de fechas `vigente_desde` de parámetros respecto a su norma, cambio de `DIA_LIMITE_NO_REPORTE` a unidad `DIAS_TERMINO`, parámetros y columnas clase B de prevención de lavado (`DEC-93`, `DEC-94`, `CA-11`), y soporte de suplencia temporal del oficial de cumplimiento con el calendario de feriados de la caja (`reg_feriado`, `aud_suplencia_rol`, `PLAZO_SUPLENCIA_OC`, prueba `T11`, `CA-12`).

## Condiciones obligatorias de la excepción controlada (Product Owner)

1. **Precondición estricta de Sprint 2:** `SCRUM-82` **se cierra y acepta por Pablo Criollo antes de iniciar `SCRUM-37`** (sin ejecución en paralelo con `SCRUM-37`).
2. **Prueba de reproducción y descarte por cada defecto:** cada defecto corregido lleva una prueba automatizada en SQLite (`T01` a `T11` en `probar_esquema.py`) que lo reproduce antes del cambio en el esquema y lo descarta después (`INSERT` directo en estados finales, `R-05` por origen, `segmento_id`, vista de cierre sin `CIERRE`, tasa máxima con `NULL` + siembra de `cre_tasa_maxima`, `hash_clave` y PII fuera de bitácora, FK `regimen_prevencion → reg_norma` con `JPRF-T-2025-0158` en grupo 3, `DIA_LIMITE_NO_REPORTE` en `DIAS_TERMINO`, parámetros con `vigente_desde >= norma.vigente_desde`, blindaje de sesión/actor y suplencia temporal `T11`).
3. **Segregación y control GitHub:** se tramita mediante PR sobre rama principal protegida (sin push directo), revisada por un agente distinto del productor (`Productor ≠ Revisor`) y con **aprobación obligatoria de `@PabloC2A` (Pablo Criollo) vía `.github/CODEOWNERS`** (`03_datos/**`), trabajo `proteccion-datos` en CI y etiqueta de trazabilidad `excepcion-scrum-82`.

## Archivos permitidos por rol

Cada rol opera únicamente sobre los artefactos asignados; en esta unidad operativa no se modifica código C# de aplicación.

**Software Architect / Data Architect**

- `03_datos/modelo-fisico-sqlite/00_pragmas.sql` · **extiende**
- `03_datos/modelo-fisico-sqlite/01_tablas.sql` · **extiende**
- `03_datos/modelo-fisico-sqlite/02_indices.sql` · **extiende**
- `03_datos/modelo-fisico-sqlite/03_disparadores.sql` · **extiende**
- `03_datos/modelo-fisico-sqlite/04_vistas.sql` · **extiende**
- `03_datos/modelo-fisico-sqlite/05_semilla.sql` · **extiende**
- `03_datos/modelo-fisico-sqlite/LEEME.md` · **extiende**
- `03_datos/modelo-fisico-sqlite/schema_completo.sql` · **extiende**
- `03_datos/modelo-fisico-sqlite/caja-inicial.db` · **extiende**
- `03_datos/modelo-fisico-sqlite/pruebas/construir_base.py` · **crea**

**QA Engineer / Revisor independiente**

- `03_datos/modelo-fisico-sqlite/pruebas/probar_esquema.py` · **crea** · Pruebas SQLite automatizadas antes/después sobre copia temporal de `03_datos/modelo-fisico-sqlite/caja-inicial.db` (sin modificar la base fuera del PR autorizado de `SCRUM-82`).
- `03_datos/modelo-fisico-sqlite/pruebas/verificar_entrega.py` · **crea** · Verificación integral de paridad SQLite ↔ `.xlsx` ↔ `.drawio` ↔ SDD.

## Criterios de aceptación

Criterios verificables en SQLite mediante pruebas automatizadas antes/después sobre copia temporal de `caja-inicial.db`:

- **CA-1 (Saldo protegido por movimiento).** Ningún saldo guardado en `aho_saldo_componente` cambia sin un movimiento asociado en `aho_movimiento_ahorro`; todo intento de inserción o actualización directa del saldo sin el movimiento correspondiente es rechazado por el disparador de base de datos.
- **CA-2 (Cuadre del saldo resultante).** El campo `saldo_resultante` registrado en `aho_movimiento_ahorro` coincide exactamente con el saldo anterior del componente más o menos el valor del movimiento según su naturaleza (`trg_aho_movimiento_ahorro__saldo_resultante`), rechazando descuadres y todo retiro que deje saldo negativo, ordenado por una secuencia entera monotónica (`secuencia_movimiento`).
- **CA-3 (Idempotencia única).** Ninguna operación se registra dos veces por idempotencia; todo intento de insertar un segundo registro con el mismo identificador de comando u operación es rechazado por la base de datos.
- **CA-4 (Vista de conciliación).** Existe en `03_datos/modelo-fisico-sqlite/04_vistas.sql` (y compilada en `schema_completo.sql` y `caja-inicial.db`) la vista de conciliación de saldos vs movimientos que contrasta el saldo guardado en `aho_saldo_componente` contra la suma neta de movimientos en `aho_movimiento_ahorro`, devolviendo cero diferencias en estado consistente.
- **CA-5 (Bloqueo `BEFORE INSERT` de estados finales).** Disparadores `BEFORE INSERT` impiden insertar filas ya marcadas en estado final (`APROBADO` o equivalentes) eludiendo `BEFORE UPDATE` en `con_asiento_contable`, `cre_informe_calificacion`, `rep_reporte_emitido` y `aud_solicitud_aprobacion`.
- **CA-6 (`R-05` por origen).** `con_asiento_contable` distingue el `origen` (`AUTOMATICO` vs `MANUAL`), habilitando la contabilización atómica automática sin bloqueo por `R-05` (`elaborado_por = aprobado_por`) y manteniendo estricta segregación en asientos manuales.
- **CA-7 (`segmento_id` nullable en matriz contable).** `con_matriz_contable.segmento_id` es nullable (con validación contextual) para soportar operaciones no crediticias y asientos contables compuestos.
- **CA-8 (Vista de cierre `v_con_saldo_cuenta_corte` sin `CIERRE`).** La vista excluye asientos de tipo `CIERRE` sobre los grupos `4` y `5` y preserva correctamente las cuentas de los grupos `6` y `7`.
- **CA-9 (Tasa máxima sin fallo por `NULL` y siembra de `cre_tasa_maxima`).** `cre_credito` incorpora `CHECK (fecha_desembolso IS NULL OR tasa_maxima_aplicada IS NOT NULL)`; `trg_cre_credito__tasa_maxima_alta` y `trg_cre_credito__tasa_maxima_desembolso` abortan también cuando `cre_tasa_maxima` no devuelve tope vigente; y `05_semilla.sql` siembra los topes BCE vigentes en `cre_tasa_maxima` junto con el segmento `MICRO_ACUM_AMPLIADA`.
- **CA-10 (`hash_clave` y PII fuera de `aud_bitacora_auditoria`).** Los disparadores de auditoría excluyen `hash_clave` (registrando solo un indicador booleano neutro de cambio de clave), compartimentan o enmascaran campos sensibles de `pla_alerta_lavado`/`pla_reporte_ros` y excluyen PII cruda de `per_persona` y `per_persona_direccion` en compatibilidad con `RGLOPDP Art. 9`.
- **CA-11 (FK de `regimen_prevencion` a `reg_norma` con `JPRF-T-2025-0158` en grupo 3, coherencia de vigencias, `DIA_LIMITE_NO_REPORTE` en `DIAS_TERMINO` y prevención de lavado A/B/C).** Sustituir el `CHECK` de `reg_grupo_caja.regimen_prevencion` por una clave foránea hacia `reg_norma (norma_id)` con `JPRF-T-2025-0158` (vigente desde `2025-07-29`) asignada en `05_semilla.sql` al grupo 3 (`G3`, aplicando valores de `SEPS-2025-0174` por referencia según `DEC-91`) y `SEPS-2025-0174` en grupos 1 y 2 (`G1`, `G2`), sembrar `JPRFM-2026-052-F`, `SEPS-IGT-INR-INGINT-2021-0038`, `SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345` y `SEPS-IGT-2025-0100`, registrar los cinco parámetros y siete artículos `0158` de prevención de lavado (`DEC-93`, `DEC-94`), limitar `pla_contraparte.frecuencia_actualizacion_meses` a `1..12` y garantizar que ningún parámetro tenga `vigente_desde` anterior al `vigente_desde` de su norma; cambiar en `05_semilla.sql` la unidad de `DIA_LIMITE_NO_REPORTE` de `DIA_DEL_MES` a `DIAS_TERMINO` (`10` días término posteriores al fin de mes, Ley de Lavado Art. 59); ampliar `aud_incidente_seguridad` con `fecha_conocimiento`, `notificado_seps`, `notificado_csirt`, `notificado_desde_encargado`, `riesgo_improbable` y `justificacion_riesgo`; e incluir `PRAGMA auto_vacuum = INCREMENTAL`, FK `firmado_contador`, tabla `RegistroEjecuciones` (`SCRUM-86`), atributos NIC 16 (`tes_activo_fijo`) y DPF (`tes_inversion`), `1603/5104/7109`, bloqueo `Art. 316` y `MULTA = 0`.
- **CA-12 (Suplencia temporal del oficial de cumplimiento y calendario de feriados — prueba `T11`).** Las tablas `aud_suplencia_rol` (con `resolucion_organo_control_id` opcional por `DEC-87` opción `a`) y `reg_feriado` (`DEC-92`), el parámetro `PLAZO_SUPLENCIA_OC` (`30` `DIAS_TERMINO` con tope legal `<= 30`) y sus disparadores (días hábiles descontando los feriados vigentes de la caja, incluido un feriado trasladado y uno local, y cierre atómico de rol) permiten la excepción acotada `REPRESENTANTE_LEGAL → OFICIAL_CUMPLIMIENTO`, validada por `T11` en `03_datos/modelo-fisico-sqlite/pruebas/probar_esquema.py`. La base rechaza la suplencia que no registra el propio representante legal.
- **CA-13 (Orden del juez o de la UAFE en el bloqueo — `verificar_entrega.py`, `SCRUM-144` CA-10).** `aho_bloqueo_ahorro` guarda `orden_numero`, `orden_autoridad`, `orden_recibida_en`, `ratificacion_numero` y `levantamiento_numero`; la base exige la orden completa en los bloqueos `JUDICIAL` y `RETENCION_PLA`, no la admite en los demás tipos, admite la ratificación solo en `RETENCION_PLA` y no libera un bloqueo de orden sin `levantamiento_numero`. La semilla trae `PLAZO_VIGENCIA_INMOVILIZACION_UAFE` (`8` `DIAS`, Ley de Lavado Art. 17.3).
## Trabajo por rol

1. **Software Architect / Data Architect.** Llevar el esquema definitivo a `03_datos/modelo-fisico-sqlite/`, regenerar `schema_completo.sql` y `caja-inicial.db`, y verificar integridad referencial (`PRAGMA foreign_key_check`) y `PRAGMA integrity_check`.
2. **QA Engineer / Revisor independiente.** Escribir y ejecutar en SQLite las pruebas automatizadas que reproducen cada defecto antes de aplicar el esquema definitivo y comprueban su corrección después; emitir revisión independiente (`Productor ≠ Revisor`) previa a la aceptación del Product Owner.

## Depende de o invoca

U-00. `U-02` continúa este trabajo con el generador del esquema, la clasificación de los disparadores, los códigos `E-…` y la fecha operativa (`ADR-034`, `ADR-036`, `ADR-038`).
