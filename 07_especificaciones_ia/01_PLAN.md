# Plan de implementación

Estado: **APPROVED**, aprobado por Pablo Criollo (Product Owner) el **19/11/2026**, con replanificación del 24/11/2026 conforme a [ADR.md](../00_gobernanza/ADR.md) y las decisiones `DEC-16`, `DEC-17` y `DEC-80` a `DEC-83`. El [lote de sincronización](../02_planificacion/CAMBIOS_PARA_JIRA.md) registra los cambios pendientes de aplicar en Jira (`DEC-04`) y de reflejar en su exportación.

El plan organiza la construcción y puesta en marcha de la V1 en **15 sprints de dos semanas** (**14 sprints de construcción** + **Sprint 15 arranque piloto `SCRUM-88`**), seguidos de la operación paralela asistida hasta completar **dos cierres mensuales** (horizonte total orientativo de **~38 semanas** hasta producción). Desde el Hito 1 (Sprint 6) la caja piloto opera además un **paralelo temprano sin efecto oficial** de ahorro y caja (`DEC-35`). Dentro de cada sprint se ubican primero las unidades habilitantes de las que dependen las siguientes.

## Objetivo del producto (Product Goal — V1)

Entregar a las cajas comunales y cajas de ahorro del Ecuador una plataforma única, segura y auditable para operar ahorro, crédito, contabilidad, tesorería, gobierno institucional, prevención de lavado y reportes regulatorios conforme a la normativa vigente de la SEPS, la JPRF, la UAFE y la LOPDP, validada mediante piloto operativo de dos cierres mensuales cuadrados.

## Definición de Terminado (DoD) técnica y regulatoria

### DoD permanente (todo incremento V1)
1. **Compilación y pruebas:** `dotnet build SICAFIN.sln -warnaserror`, pruebas `[Trait("Criterio", ...)]`, pruebas negativas contra disparadores reales de `caja-inicial.db` y pruebas de arquitectura en verde.
2. **Segregación y revisión independiente (EGM):** revisión `revisor-critico` en solo lectura y revisión cruzada humana (Pablo Criollo ↔ Denis Ruiz), más aprobación expresa del Product Owner.
3. **Control humano y trazabilidad (`DEC-43`):** toda operación vincula al actor con su sesión activa vigente (`aud_sesion_usuario`), conserva usuario, rol, marca temporal UTC y evidencia, y bloquea borrado físico en tablas financieras/contables.
4. **Cumplimiento parametrizado (`DEC-36`, `DEC-65`):** ningún umbral, tasa ni plazo regulatorio está codificado en C#; todos se leen desde `reg_parametro_normativo` vigente con respaldo en norma oficial no derogada y reflejan cambios paramétricos sin recompilar.
5. **Protección de datos y errores funcionales:** traducción íntegra de rechazos mediante `ITraductorErrores` en español de Ecuador sin exponer credenciales ni detalles internos, y registro de acceso a datos personales en bitácora.

### DoD específica del Sprint 1 (arranque regulado)
1. Solución base (`SCRUM-154` / `U-00`) compilando con `AnalysisLevel=10.0` y `TreatWarningsAsErrors=true`, separación de proyectos, fijación transitiva en `Directory.Packages.props` (`CentralPackageTransitivePinningEnabled=true`) y puerta de calidad de licencias sobre el grafo resuelto (`DEC-88`, `ADR-033`: paquetes aprobados en `LICENCIAS_TERCEROS.md`, cero `<PackageReference>` directos a `SixLabors.*` y cero licencias AGPL/GPL/comerciales) validadas por pruebas `Categoria=Arquitectura`, y generación de `AVISOS_TERCEROS.txt`.
2. Fábrica única de conexiones (`SCRUM-80`) con `Microsoft.Data.Sqlite.Core` (`10.0.15`) + `SQLite3MC.PCLRaw.bundle` (`2.7.1`, `>= 2.7.1`, MIT, compatible SQLCipher v4), custodia de clave con DPAPI (`ADR-031`), `Pooling=False`, `00_pragmas.sql` (`WAL`, `synchronous=FULL`, `foreign_keys=ON`), verificación de encabezado no-plaintext e integridad al arrancar y prueba de `PRAGMA incremental_vacuum` sobre base cifrada.
3. Núcleo compartido (`SCRUM-155` / `U-01`) con dinero `long` en centavos (`MidpointRounding.AwayFromZero`), idempotencia (`aud_comando_procesado`), `UnidadDeTrabajo` con `BEGIN IMMEDIATE`, sesión con secreto aleatorio ≥ 256 bits guardado solo por `huella_token` SHA-256 (nunca en bitácora ni logs) y rechazo por gRPC de la sesión técnica de `sistema`.
4. Prueba de concurrencia (`SCRUM-26`) con 5 estaciones simultáneas en red local: `0` errores de concurrencia, `0` operaciones perdidas o duplicadas y `p95 < 500 ms`.
5. Revisión independiente EGM sin hallazgos críticos ni altos y aceptación del Product Owner antes de iniciar el Sprint 2.

## Orden de ejecución y puntos de control

1. **Base técnica (Sprint 1):** `SCRUM-154` (`U-00` esqueleto de la solución, pruebas de arquitectura y puerta de licencias `DEC-88`, 8 pts) → `SCRUM-80` fábrica de conexiones, arranque cifrado con SQLite3 Multiple Ciphers y medición del costo de apertura de `ADR-039` (6 pts) → `SCRUM-155` (`U-01` núcleo compartido, 13 pts) → `SCRUM-26` ADR de motor y prueba de carga concurrente (2 pts), totalizando **29 puntos** (`DEC-82`). `SCRUM-81` (catálogo de errores) abre el Sprint 3, antes de `SCRUM-83`. *Control:* DoD específica del Sprint 1 completa.
2. **Esquema definitivo y unidad piloto de ingeniería (Sprint 2):** **`SCRUM-82`** (incorporación controlada del esquema definitivo con pruebas antes/después por defecto, revisor independiente y aprobación obligatoria del propietario vía `.github/CODEOWNERS`) **se ejecuta, cierra y acepta por el Product Owner antes de iniciar `U-02`**; `U-02` (generador del esquema, clasificación de disparadores, códigos `E-…` y fecha operativa; `ADR-034`, `ADR-036`, `ADR-038`) se cierra y acepta antes de iniciar `SCRUM-37`. Una vez cerradas `SCRUM-82` y `U-02`, arranca **`SCRUM-37`** (`CU-D8.8` Mantener plan de cuentas y matriz contable, 3 puntos), primera historia funcional tras la base técnica, con las reglas físicas definitivas en SQLite y sin flujos de efectivo ni PLA. *Control:* revisión independiente EGM completa y pruebas de integración en verde antes de escalar el resto del sprint.
3. **Secuencias comunes y consolidación de entidades compartidas:** `SCRUM-83` (`SD-C1`, Sprint 3), `SCRUM-85` (`SD-C3`, Sprint 4), `SCRUM-147` (`SD-C4`, Sprint 4), `SCRUM-84` (`SD-C2`, inicio del Sprint 5 tras `SCRUM-106`) y `SCRUM-153` (`SD-C5`, Sprint 9). Los artefactos de **entidades compartidas** (`Caja`, `TurnoCaja`, `Transaccion`, `AsientoContable`, `CuentaAhorro`, `AlertaLavado`, `ModuloComun`, sus repositorios y contratos gRPC) incorporan y respetan las correcciones consolidadas de **`SCRUM-45`, `SCRUM-46`, `SCRUM-83` y `SCRUM-84`** (propiedad de creación/extensión, contabilización atómica sin asientos sueltos, control PLA previo con oficial vigente y política de persistencia de tablas hijas).
4. **Oficial de cumplimiento antes de alertas:** `SCRUM-107` (`CU-D4.2`, Sprint 4) y `SCRUM-106` (`CU-D4.1`, inicio del Sprint 5 con designación del oficial) preceden a `SCRUM-84` (`SD-C2`), `SCRUM-46` y `SCRUM-47` debido a la obligatoriedad física de `pla_alerta_lavado.oficial_id`.
5. **Propiedad de archivos compartidos:** la primera unidad del plan que declara un archivo compartido lo **crea**; las unidades posteriores únicamente lo **extienden** dentro de su rol permitido y dependen de la unidad creadora (`DEC-81`).
6. **Cierre de sprint y transición a piloto (`Sprint 15`):** al concluir cada sprint, todas las unidades planificadas deben pasar compilación estática (`AnalysisLevel=10.0`), pruebas de criterios `[Trait("Criterio", ...)]`, pruebas de arquitectura y revisión independiente EGM. En el **Sprint 15** se ejecuta el arranque piloto `SCRUM-88` en caja real y continúa el paralelo asistido hasta completar dos cierres mensuales cuadrados sin defectos críticos o altos abiertos.

## Riesgos de ejecución y mitigación

| Riesgo | Mitigación técnica y operativa |
|---|---|
| Reglas de negocio repartidas entre dominio y base | Cada unidad aplica la política de `ADR-034`: las decisiones de negocio en el dominio con pruebas sin base; los disparadores que permanecen se prueban con rechazo real desde `caja-inicial.db`, traducido por su código `E-…` |
| Modificación de archivos fuera de alcance o ruptura de capas | Verificación de alcance por rol, pruebas de arquitectura (`Categoria=Arquitectura`) y revisión independiente EGM antes de integrar |
| Desalineación entre especificaciones y esquema físico | Las entidades compartidas y mapeos siguen `SCRUM-45`, `SCRUM-46`, `SCRUM-83`, `SCRUM-84` y la política de tablas hijas de `00_ESPECIFICACION_GENERAL.md` |
| Degradación por concurrencia o manejo incorrecto de sesión SQLite | `Pooling=False` / limpieza `AsyncLocal` en `ctx_sesion()`, `BEGIN IMMEDIATE` en `UnidadDeTrabajo` y prueba de carga `SCRUM-26` |
| Dependencias circulares o desfase de orden entre unidades | Planificación verificada sin dependencias invertidas respecto al orden de sprints |

## Verificación de dependencias entre sprints

| Unidad | Sprint | Hallazgo de precedencia |
|---|---|---|
| — | — | Ninguno: toda unidad se planifica en el sprint de sus dependencias o en uno posterior |

## Resumen numérico del alcance

| Bloque | Elementos Jira | Total unidades | Puntos Jira | Estado |
|---|---|---|---|---|
| Versión 1 (Sprints 1–15) | 100 (84 historias + 16 tareas, incluidas `SCRUM-154`, `SCRUM-155` y `U-02`) | **100** | **402** | `APPROVED` |
| Versión 2 (fuera de V1) | 17 | **17** | 52 | `DRAFT` |
| **Total del catálogo** | **117** | **117** | **454** | — |

## Unidades por sprint

### Sprint 1 · 29 puntos
**Objetivo del sprint:** Establecer la base operativa y el acceso único seguro a los datos, comprobando operación simultánea en red local sin pérdida ni duplicación de operaciones.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-154 / U-00](unidades/U-00_esqueleto-de-la-solucion.md) Esqueleto de la solución y pruebas de arquitectura | LISTA | 8 | — |
| 2 | [SCRUM-80](unidades/SCRUM-80_fabrica-de-conexiones-y-prueba-de-arranque.md) Fábrica de conexiones y prueba de arranque | LISTA | 6 | SCRUM-154 (U-00) |
| 3 | [SCRUM-155 / U-01](unidades/U-01_nucleo-compartido.md) Núcleo compartido: puertos, resultado, dinero, contrato base, sesión, idempotencia, persistencia y composición | LISTA | 13 | SCRUM-154 (U-00), SCRUM-80 |
| 4 | [SCRUM-26](unidades/SCRUM-26_adr-de-motor-de-base-de-datos-y-concurrencia.md) ADR de motor de base de datos y concurrencia | LISTA | 2 | SCRUM-80, SCRUM-154 (U-00) |

### Sprint 2 · 31 puntos
**Objetivo del sprint:** Dejar el esquema definitivo generado y clasificado (`SCRUM-82`, `U-02`) y habilitar el acceso autenticado con control de usuarios y roles, y el consentimiento de datos personales sobre ese esquema.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-82](unidades/SCRUM-82_cerrar-los-hallazgos-que-el-probador-permite.md) Cerrar los hallazgos del modelo y llevar el esquema definitivo al repositorio (se cierra y acepta antes de `SCRUM-37`) | OPERATIVA / DISEÑO | 5 | U-00 |
| 2 | [SCRUM-156 / U-02](unidades/U-02_generador-del-esquema-y-clasificacion-de-disparadores.md) Generador del esquema, clasificación de disparadores y fecha operativa (se cierra y acepta antes de `SCRUM-37`) | OPERATIVA / DISEÑO | 13 | U-00, SCRUM-82 |
| 3 | [SCRUM-31](unidades/SCRUM-31_cu-d13-1-iniciar-sesion.md) CU-D13.1 Iniciar sesión | LISTA | 3 | U-01, U-00 |
| 4 | [SCRUM-32](unidades/SCRUM-32_cu-d13-2-administrar-usuarios-y-roles.md) CU-D13.2 Administrar usuarios y roles | LISTA | 8 | U-01, SCRUM-31 |
| 5 | [SCRUM-40](unidades/SCRUM-40_cu-d3-2-registrar-consentimiento-de-datos.md) CU-D3.2 Registrar consentimiento de datos | LISTA | 2 | U-01 |

### Sprint 3 · 31 puntos
**Objetivo del sprint:** Poner en marcha la contabilización automática, la configuración de la caja y su oficina única, el registro de personas, el producto de ahorro y el plan de cuentas contable validado sobre el esquema generado.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-81](unidades/SCRUM-81_catalogo-de-errores-funcionales.md) Catálogo de errores funcionales | LISTA | 3 | U-01, SCRUM-80, U-02 |
| 2 | [SCRUM-37](unidades/SCRUM-37_cu-d8-8-mantener-plan-de-cuentas-y-matriz-contab.md) CU-D8.8 Mantener plan de cuentas y matriz contable | LISTA | 3 | U-01, SCRUM-82, U-02 |
| 3 | [SCRUM-83](unidades/SCRUM-83_sd-c1-contabilizar-una-transaccion.md) SD-C1 Contabilizar una transacción | LISTA | 5 | U-01, SCRUM-80, SCRUM-81, SCRUM-37, U-02 |
| 4 | [SCRUM-34](unidades/SCRUM-34_cu-d13-3-configurar-institucion-y-oficinas.md) CU-D13.3 Configurar institución y oficinas | LISTA | 3 | U-01, SCRUM-31 |
| 5 | [SCRUM-36](unidades/SCRUM-36_cu-d13-5-mantener-catalogos-externos.md) CU-D13.5 Mantener catálogos externos | LISTA | 5 | U-01, SCRUM-31 |
| 6 | [SCRUM-38](unidades/SCRUM-38_cu-d12-1-definir-producto-de-ahorro.md) CU-D12.1 Definir producto de ahorro | LISTA | 5 | U-01 |
| 7 | [SCRUM-39](unidades/SCRUM-39_cu-d3-1-registrar-persona.md) CU-D3.1 Registrar persona | LISTA | 5 | U-01, SCRUM-40 |
| 8 | [SCRUM-142](unidades/SCRUM-142_cu-d13-9-desbloquear-o-dar-de-baja-a-un-usuario.md) CU-D13.9 Desbloquear o dar de baja a un usuario | LISTA | 2 | U-01, SCRUM-31 |

### Sprint 4 · 31 puntos
**Objetivo del sprint:** Activar los controles previos a la operación de ventanilla: cajas, sesiones de órganos, requisitos del cargo, debida diligencia, turnos, doble firma, límites normativos y respaldo.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-85](unidades/SCRUM-85_sd-c3-verificar-limites-normativos.md) SD-C3 Verificar límites normativos | LISTA | 2 | U-01, SCRUM-83 |
| 2 | [SCRUM-147](unidades/SCRUM-147_sd-c4-presentar-y-exportar-un-reporte.md) SD-C4 Presentar y exportar un reporte | LISTA | 3 | U-01, U-00 |
| 3 | [SCRUM-35](unidades/SCRUM-35_cu-d13-4-configurar-cajas-y-tipos-de-transaccion.md) CU-D13.4 Configurar cajas y tipos de transacción | LISTA | 3 | U-01, SCRUM-34, SCRUM-31 |
| 4 | [SCRUM-43](unidades/SCRUM-43_cu-d4-3-registrar-sesion-y-resoluciones.md) CU-D4.3 Registrar sesión y resoluciones | LISTA | 5 | U-01, SCRUM-40 |
| 5 | [SCRUM-44](unidades/SCRUM-44_cu-d11-1-aplicar-debida-diligencia.md) CU-D11.1 Aplicar debida diligencia | LISTA | 5 | U-01, SCRUM-39 |
| 6 | [SCRUM-45](unidades/SCRUM-45_cu-d1-1-abrir-turno.md) CU-D1.1 Abrir turno | LISTA | 2 | U-01, SCRUM-31, SCRUM-35 |
| 7 | [SCRUM-50](unidades/SCRUM-50_cu-d2-1-aprobar-operacion-con-doble-firma.md) CU-D2.1 Aprobar operación con doble firma | LISTA | 3 | U-01, SCRUM-83 |
| 8 | [SCRUM-65](unidades/SCRUM-65_cu-d12-3-configurar-canales-de-pago.md) CU-D12.3 Configurar canales de pago | LISTA | 2 | U-01, SCRUM-38 |
| 9 | [SCRUM-87](unidades/SCRUM-87_probar-respaldo-y-restauracion.md) Probar respaldo y restauración | LISTA | 3 | U-01, SCRUM-80 |
| 10 | [SCRUM-107](unidades/SCRUM-107_cu-d4-2-verificar-requisitos-del-cargo.md) CU-D4.2 Verificar requisitos del cargo | LISTA | 3 | U-01, SCRUM-43, SCRUM-40 |

### Sprint 5 · 30 puntos
**Objetivo del sprint:** Completar la admisión de socios, la designación del oficial de cumplimiento y los depósitos y retiros de ahorro con control preventivo de lavado en efectivo.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-41](unidades/SCRUM-41_cu-d3-3-admitir-socio.md) CU-D3.3 Admitir socio | LISTA | 5 | U-01, SCRUM-39, SCRUM-44, SCRUM-40 |
| 2 | [SCRUM-58](unidades/SCRUM-58_cu-d10-1-consultar-otros-reportes-contables.md) CU-D10.1 Consultar otros reportes contables | LISTA | 2 | U-01, SCRUM-147 |
| 3 | [SCRUM-89](unidades/SCRUM-89_cu-d11-6-mantener-listas-factores-y-senales-de-a.md) CU-D11.6 Mantener listas, factores y señales de alerta | LISTA | 2 | U-01, SCRUM-44 |
| 4 | [SCRUM-106](unidades/SCRUM-106_cu-d4-1-posesionar-dignatario.md) CU-D4.1 Posesionar dignatario | LISTA | 5 | U-01, SCRUM-43, SCRUM-107, SCRUM-44, SCRUM-40 |
| 5 | [SCRUM-84](unidades/SCRUM-84_sd-c2-control-de-lavado-en-efectivo.md) SD-C2 Control de lavado en efectivo | LISTA | 3 | U-01, SCRUM-83, SCRUM-106 |
| 6 | [SCRUM-46](unidades/SCRUM-46_cu-d1-2-depositar-ahorro.md) CU-D1.2 Depositar ahorro | LISTA | 8 | U-01, SCRUM-45, SCRUM-106, SCRUM-83, SCRUM-37, SCRUM-84, SCRUM-50, SCRUM-85 |
| 7 | [SCRUM-47](unidades/SCRUM-47_cu-d1-3-retirar-ahorro.md) CU-D1.3 Retirar ahorro | LISTA | 5 | U-01, SCRUM-50, SCRUM-45, SCRUM-106, SCRUM-46, SCRUM-83, SCRUM-37, SCRUM-84 |

### Sprint 6 · 29 puntos
**Objetivo del sprint:** Cerrar el flujo vertical completo de ahorro (Hito 1) con apertura de cuentas, arqueo de cierre, reversos, corrección contable, sellado diario de la bitácora y respaldo operativo según el uso (`DEC-98`).

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-42](unidades/SCRUM-42_cu-d3-4-abrir-cuenta-de-ahorro.md) CU-D3.4 Abrir cuenta de ahorro | LISTA | 3 | U-01, SCRUM-46, SCRUM-40 |
| 2 | [SCRUM-48](unidades/SCRUM-48_cu-d1-7-cerrar-turno-con-arqueo.md) CU-D1.7 Cerrar turno con arqueo | LISTA | 5 | U-01, SCRUM-45, SCRUM-46 |
| 3 | [SCRUM-51](unidades/SCRUM-51_cu-d2-2-revertir-transaccion.md) CU-D2.2 Revertir transacción | LISTA | 5 | U-01, SCRUM-50, SCRUM-46, SCRUM-43 |
| 4 | [SCRUM-54](unidades/SCRUM-54_cu-d8-2-corregir-asiento.md) CU-D8.2 Corregir asiento | LISTA | 3 | U-01, SCRUM-37, SCRUM-46 |
| 5 | [SCRUM-86](unidades/SCRUM-86_ejecuciones-de-procesos-programados-e-identidade.md) Ejecuciones de procesos programados e identidades de sistema | LISTA | 3 | U-01, SCRUM-80, U-02 |
| 6 | [SCRUM-139](unidades/SCRUM-139_cu-d16-1-respaldar-y-restaurar-la-base.md) CU-D16.1 Respaldar y restaurar la base | LISTA | 8 | U-01, SCRUM-61, SCRUM-87 |
| 7 | [SCRUM-61](unidades/SCRUM-61_cu-d15-7-sellar-bitacora.md) CU-D15.7 Sellar bitácora | LISTA | 2 | U-01, SCRUM-40 |

### Sprint 7 · 30 puntos
**Objetivo del sprint:** Consolidar el núcleo contable (Hito 3) con asientos manuales, cuadre de auxiliares, intereses diarios y capitalización, y habilitar el versionado de parámetros normativos y el arranque de productos y expedientes de crédito.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-53](unidades/SCRUM-53_cu-d8-1-registrar-asiento-manual.md) CU-D8.1 Registrar asiento manual | LISTA | 3 | U-01, SCRUM-54, SCRUM-37, SCRUM-48, SCRUM-46 |
| 2 | [SCRUM-55](unidades/SCRUM-55_cu-d8-3-cuadrar-auxiliares-con-la-contabilidad.md) CU-D8.3 Cuadrar auxiliares con la contabilidad | LISTA | 3 | U-01, SCRUM-37, SCRUM-83, SCRUM-58, SCRUM-46 |
| 3 | [SCRUM-56](unidades/SCRUM-56_cu-d1-5-cobrar-cargo-del-socio.md) CU-D1.5 Cobrar cargo del socio | LISTA | 3 | U-01, SCRUM-45, SCRUM-106, SCRUM-46, SCRUM-43, SCRUM-83, SCRUM-37, SCRUM-84, SCRUM-50 |
| 4 | [SCRUM-59](unidades/SCRUM-59_cu-d15-1-devengar-interes-diario.md) CU-D15.1 Devengar interés diario | LISTA | 3 | U-01, SCRUM-61, SCRUM-38, SCRUM-46 |
| 5 | [SCRUM-60](unidades/SCRUM-60_cu-d15-2-capitalizar-intereses.md) CU-D15.2 Capitalizar intereses | LISTA | 3 | U-01, SCRUM-61, SCRUM-46, SCRUM-83, SCRUM-37, SCRUM-59, SCRUM-50 |
| 6 | [SCRUM-62](unidades/SCRUM-62_cu-d1-8-emitir-certificado-o-estado-de-cuenta.md) CU-D1.8 Emitir certificado o estado de cuenta | LISTA | 3 | U-01, SCRUM-45, SCRUM-40, SCRUM-61 |
| 7 | [SCRUM-63](unidades/SCRUM-63_cu-d12-5-versionar-parametro-normativo.md) CU-D12.5 Versionar parámetro normativo | LISTA | 3 | U-01, SCRUM-38 |
| 8 | [SCRUM-64](unidades/SCRUM-64_cu-d12-2-definir-producto-de-credito.md) CU-D12.2 Definir producto de crédito | LISTA | 3 | U-01, SCRUM-38, SCRUM-63 |
| 9 | [SCRUM-68](unidades/SCRUM-68_cu-d5-2-completar-expediente-de-credito.md) CU-D5.2 Completar expediente de crédito | LISTA | 3 | U-01, SCRUM-40 |
| 10 | [SCRUM-140](unidades/SCRUM-140_cu-d16-2-actualizar-version-y-migrar-la-base.md) CU-D16.2 Actualizar versión y migrar la base | LISTA | 3 | U-01, SCRUM-139, SCRUM-61, SCRUM-87 |

### Sprint 8 · 29 puntos
**Objetivo del sprint:** Habilitar el cierre de período contable, la recepción y análisis de solicitudes de crédito, el cobro de cuotas, la cobranza y las transferencias entre cuentas.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-57](unidades/SCRUM-57_cu-d8-4-cerrar-periodo-contable.md) CU-D8.4 Cerrar período contable | LISTA | 5 | U-01, SCRUM-55, SCRUM-139, SCRUM-37, SCRUM-83, SCRUM-58, SCRUM-46 |
| 2 | [SCRUM-66](unidades/SCRUM-66_cu-d12-4-mantener-manual-de-credito.md) CU-D12.4 Mantener manual de crédito | LISTA | 5 | U-01, SCRUM-38 |
| 3 | [SCRUM-67](unidades/SCRUM-67_cu-d5-1-recibir-solicitud-de-credito.md) CU-D5.1 Recibir solicitud de crédito | LISTA | 3 | U-01, SCRUM-106, SCRUM-68, SCRUM-46, SCRUM-64, SCRUM-85 |
| 4 | [SCRUM-69](unidades/SCRUM-69_cu-d5-3-analizar-capacidad-de-pago.md) CU-D5.3 Analizar capacidad de pago | LISTA | 5 | U-01, SCRUM-68, SCRUM-40 |
| 5 | [SCRUM-74](unidades/SCRUM-74_cu-d1-4-cobrar-cuota-de-credito.md) CU-D1.4 Cobrar cuota de crédito | LISTA | 5 | U-01, SCRUM-45, SCRUM-106, SCRUM-46, SCRUM-65, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-84, SCRUM-50 |
| 6 | [SCRUM-94](unidades/SCRUM-94_cu-d6-1-gestionar-cobranza.md) CU-D6.1 Gestionar cobranza | LISTA | 3 | U-01, SCRUM-63, SCRUM-40, SCRUM-51 |
| 7 | [SCRUM-148](unidades/SCRUM-148_cu-d1-9-transferir-entre-cuentas.md) CU-D1.9 Transferir entre cuentas | LISTA | 3 | U-01, SCRUM-106, SCRUM-45, SCRUM-46, SCRUM-83, SCRUM-37, SCRUM-50, SCRUM-85 |

### Sprint 9 · 28 puntos
**Objetivo del sprint:** Completar los reportes contables básicos del Hito 3, la resolución de créditos en comité, la mora y débito automático, la precancelación, las políticas de riesgo y la conciliación bancaria.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-70](unidades/SCRUM-70_cu-d5-4-resolver-solicitud-en-comite.md) CU-D5.4 Resolver solicitud en comité | LISTA | 5 | U-01, SCRUM-68, SCRUM-69, SCRUM-66, SCRUM-43 |
| 2 | [SCRUM-75](unidades/SCRUM-75_cu-d15-3-generar-mora-y-debitar-cuotas-vencidas.md) CU-D15.3 Generar mora y debitar cuotas vencidas | LISTA | 5 | U-01, SCRUM-61, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-50 |
| 3 | [SCRUM-95](unidades/SCRUM-95_cu-d6-2-precancelar-credito.md) CU-D6.2 Precancelar crédito | LISTA | 5 | U-01, SCRUM-45, SCRUM-106, SCRUM-94, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-84, SCRUM-50 |
| 4 | [SCRUM-96](unidades/SCRUM-96_cu-d12-6-fijar-politicas-de-riesgo-y-cumplimient.md) CU-D12.6 Fijar políticas de riesgo y cumplimiento | LISTA | 2 | U-01, SCRUM-38 |
| 5 | [SCRUM-98](unidades/SCRUM-98_cu-d9-1-conciliar-cuenta-bancaria.md) CU-D9.1 Conciliar cuenta bancaria | LISTA | 3 | U-01 |
| 6 | [SCRUM-146](unidades/SCRUM-146_cu-d10-7-consultar-reportes-contables-basicos.md) CU-D10.7 Consultar reportes contables básicos | LISTA | 5 | U-01, SCRUM-58, SCRUM-147 |
| 7 | [SCRUM-153](unidades/SCRUM-153_sd-c5-compensar-los-efectos-de-una-transaccion-r.md) SD-C5 Compensar los efectos de una transacción revertida | LISTA | 3 | U-01, SCRUM-83 |

### Sprint 10 · 29 puntos
**Objetivo del sprint:** Incorporar el movimiento de efectivo con bóveda, la concesión de créditos, la calificación y provisiones de cartera, la baja de socios, las órdenes de pago e ingreso, el arqueo sorpresivo y la marcación de cuentas inactivas.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-49](unidades/SCRUM-49_cu-d1-6-mover-efectivo-con-la-boveda.md) CU-D1.6 Mover efectivo con la bóveda | LISTA | 3 | U-01, SCRUM-45, SCRUM-46, SCRUM-83, SCRUM-37, SCRUM-50 |
| 2 | [SCRUM-72](unidades/SCRUM-72_cu-d5-5-conceder-credito.md) CU-D5.5 Conceder crédito | LISTA | 8 | U-01, SCRUM-70, SCRUM-68, SCRUM-51, SCRUM-66 |
| 3 | [SCRUM-76](unidades/SCRUM-76_cu-d3-5-dar-de-baja-socio.md) CU-D3.5 Dar de baja socio | LISTA | 2 | U-01, SCRUM-106, SCRUM-40, SCRUM-41 |
| 4 | [SCRUM-97](unidades/SCRUM-97_cu-d7-1-calificar-y-provisionar-cartera.md) CU-D7.1 Calificar y provisionar cartera | LISTA | 8 | U-01, SCRUM-96, SCRUM-83, SCRUM-46 |
| 5 | [SCRUM-150](unidades/SCRUM-150_cu-d9-5-registrar-orden-de-pago.md) CU-D9.5 Registrar orden de pago | LISTA | 2 | U-01, SCRUM-50, SCRUM-45, SCRUM-106, SCRUM-98, SCRUM-46, SCRUM-83, SCRUM-37, SCRUM-84 |
| 6 | [SCRUM-151](unidades/SCRUM-151_cu-d9-6-registrar-orden-de-ingreso.md) CU-D9.6 Registrar orden de ingreso | LISTA | 2 | U-01, SCRUM-45, SCRUM-106, SCRUM-98, SCRUM-46, SCRUM-83, SCRUM-37, SCRUM-84, SCRUM-50 |
| 7 | [SCRUM-52](unidades/SCRUM-52_cu-d2-3-hacer-arqueo-sorpresivo.md) CU-D2.3 Hacer arqueo sorpresivo | LISTA | 2 | U-01, SCRUM-50, SCRUM-48 |
| 8 | [SCRUM-143](unidades/SCRUM-143_cu-d15-8-marcar-cuentas-inactivas.md) CU-D15.8 Marcar cuentas inactivas | LISTA | 2 | U-01, SCRUM-61, SCRUM-46 |

### Sprint 11 · 26 puntos
**Objetivo del sprint:** Completar garantías, liquidación de haberes, cierre de ejercicio anual, reclasificación de grupo de la caja, órdenes judiciales y notas contables.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-71](unidades/SCRUM-71_cu-d6-5-registrar-garantia.md) CU-D6.5 Registrar garantía | LISTA | 3 | U-01, SCRUM-72, SCRUM-94, SCRUM-51, SCRUM-46 |
| 2 | [SCRUM-77](unidades/SCRUM-77_cu-d3-6-liquidar-haberes.md) CU-D3.6 Liquidar haberes | LISTA | 3 | U-01, SCRUM-76, SCRUM-94, SCRUM-106, SCRUM-40, SCRUM-46, SCRUM-83, SCRUM-37, SCRUM-84, SCRUM-41, SCRUM-50 |
| 3 | [SCRUM-109](unidades/SCRUM-109_cu-d3-7-registrar-empleado-o-proveedor.md) CU-D3.7 Registrar empleado o proveedor | LISTA | 2 | U-01, SCRUM-39, SCRUM-44, SCRUM-40 |
| 4 | [SCRUM-114](unidades/SCRUM-114_cu-d8-5-cerrar-ejercicio-y-abrir-el-siguiente.md) CU-D8.5 Cerrar ejercicio y abrir el siguiente | LISTA | 8 | U-01, SCRUM-37, SCRUM-46, SCRUM-57 |
| 5 | [SCRUM-115](unidades/SCRUM-115_cu-d15-5-reclasificar-grupo-de-la-caja.md) CU-D15.5 Reclasificar grupo de la caja | LISTA | 2 | U-01, SCRUM-106, SCRUM-61, SCRUM-46, SCRUM-107, SCRUM-34, SCRUM-85 |
| 6 | [SCRUM-144](unidades/SCRUM-144_cu-d3-8-aplicar-orden-judicial-a-una-cuenta.md) CU-D3.8 Aplicar orden judicial a una cuenta | LISTA | 5 | U-01, SCRUM-40, SCRUM-46, SCRUM-83 |
| 7 | [SCRUM-149](unidades/SCRUM-149_cu-d8-9-registrar-nota-de-debito-o-de-credito.md) CU-D8.9 Registrar nota de débito o de crédito | LISTA | 3 | U-01, SCRUM-50, SCRUM-106, SCRUM-37, SCRUM-46, SCRUM-83, SCRUM-85 |

### Sprint 12 · 30 puntos
**Objetivo del sprint:** Cerrar el ciclo integral de crédito (Hito 4) con desembolso y castigo, junto con estados financieros formales, análisis de alertas, incidentes de seguridad y carga de apertura.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-73](unidades/SCRUM-73_cu-d5-6-desembolsar-credito.md) CU-D5.6 Desembolsar crédito | LISTA | 3 | U-01, SCRUM-71, SCRUM-72, SCRUM-106, SCRUM-68, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-63, SCRUM-50, SCRUM-85, SCRUM-98 |
| 2 | [SCRUM-78](unidades/SCRUM-78_cu-d10-6-configurar-estructuras-de-reporte.md) CU-D10.6 Configurar estructuras de reporte | LISTA | 3 | U-01, SCRUM-58 |
| 3 | [SCRUM-90](unidades/SCRUM-90_cu-d11-2-analizar-alerta.md) CU-D11.2 Analizar alerta | LISTA | 3 | U-01, SCRUM-106, SCRUM-44, SCRUM-46 |
| 4 | [SCRUM-93](unidades/SCRUM-93_cu-d10-3-emitir-estados-financieros.md) CU-D10.3 Emitir estados financieros | LISTA | 5 | U-01, SCRUM-57, SCRUM-114, SCRUM-58, SCRUM-147 |
| 5 | [SCRUM-101](unidades/SCRUM-101_cu-d7-4-castigar-credito.md) CU-D7.4 Castigar crédito | LISTA | 3 | U-01, SCRUM-97, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-50 |
| 6 | [SCRUM-111](unidades/SCRUM-111_cu-d13-8-gestionar-incidente-de-seguridad.md) CU-D13.8 Gestionar incidente de seguridad | LISTA | 2 | U-01, SCRUM-31 |
| 7 | [SCRUM-117](unidades/SCRUM-117_cu-d15-6-evaluar-reglas-de-cumplimiento.md) CU-D15.6 Evaluar reglas de cumplimiento | LISTA | 3 | U-01, SCRUM-61, SCRUM-96 |
| 8 | [SCRUM-141](unidades/SCRUM-141_cu-d16-3-cargar-datos-de-apertura.md) CU-D16.3 Cargar datos de apertura | LISTA | 8 | U-01, SCRUM-139, SCRUM-37 |

### Sprint 13 · 26 puntos
**Objetivo del sprint:** Cerrar la operación completa de caja (Hito 2) con anulación de desembolso, generación del reporte de efectivo RESU, derechos del titular de datos, registro normativo y verificación de bitácora.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-79](unidades/SCRUM-79_cu-d11-4-generar-resu-y-registrar-su-envio-manua.md) CU-D11.4 Generar RESU y registrar su envío manual | LISTA | 5 | U-01, SCRUM-44, SCRUM-84, SCRUM-93, SCRUM-46 |
| 2 | [SCRUM-99](unidades/SCRUM-99_cu-d7-2-calificar-otros-activos-de-riesgo.md) CU-D7.2 Calificar otros activos de riesgo | LISTA | 3 | U-01, SCRUM-101, SCRUM-97 |
| 3 | [SCRUM-110](unidades/SCRUM-110_cu-d13-7-atender-derechos-del-titular.md) CU-D13.7 Atender derechos del titular | LISTA | 3 | U-01, SCRUM-31, SCRUM-62, SCRUM-61 |
| 4 | [SCRUM-116](unidades/SCRUM-116_cu-d12-7-registrar-norma-y-obligaciones.md) CU-D12.7 Registrar norma y obligaciones | LISTA | 5 | U-01, SCRUM-38 |
| 5 | [SCRUM-118](unidades/SCRUM-118_cu-d14-4-verificar-bitacora-y-documentos.md) CU-D14.4 Verificar bitácora y documentos | LISTA | 2 | U-01, SCRUM-40, SCRUM-61 |
| 6 | [SCRUM-145](unidades/SCRUM-145_cu-d12-8-atender-alertas-de-cumplimiento.md) CU-D12.8 Atender alertas de cumplimiento | LISTA | 2 | U-01, SCRUM-117, SCRUM-38 |
| 7 | [SCRUM-152](unidades/SCRUM-152_cu-d2-4-anular-desembolso.md) CU-D2.4 Anular desembolso | LISTA | 3 | U-01, SCRUM-50, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37 |
| 8 | [SCRUM-33](unidades/SCRUM-33_cu-d13-6-mantener-division-territorial-y-tipos-d.md) CU-D13.6 Mantener división territorial y tipos de relación | LISTA | 3 | U-01, SCRUM-31 |

### Sprint 14 · 15 puntos (capacidad 29 · 14 puntos libres para defectos y preparación del piloto)
**Objetivo del sprint:** Cerrar cumplimiento, gobierno y reportes regulatorios (Hito 5) mediante estructuras oficiales de la SEPS e informe de calificación, y formalizar los ADR-10 a ADR-13.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-92](unidades/SCRUM-92_cu-d10-4-generar-estructura-y-registrar-su-envio.md) CU-D10.4 Generar estructura y registrar su envío manual | LISTA | 8 | U-01, SCRUM-78, SCRUM-58, SCRUM-57, SCRUM-93 |
| 2 | [SCRUM-100](unidades/SCRUM-100_cu-d7-3-elaborar-informe-de-calificacion.md) CU-D7.3 Elaborar informe de calificación | LISTA | 5 | U-01, SCRUM-97, SCRUM-99, SCRUM-83, SCRUM-46 |
| 3 | [SCRUM-27](unidades/SCRUM-27_formalizar-adr-10-a-adr-13.md) Formalizar ADR-10 a ADR-13 | LISTA | 2 | U-00, SCRUM-26 |

### Sprint 15 · 8 puntos (arranque piloto + paralelo asistido hasta 2 cierres mensuales)
**Objetivo del sprint:** Cargar saldos de apertura conciliados en la caja piloto (Hito 6) e iniciar la operación paralela asistida hacia dos cierres mensuales cuadrados.

| # | Unidad | Estado | Puntos | Depende de |
|---|---|---|---|---|
| 1 | [SCRUM-88](unidades/SCRUM-88_piloto-del-producto-en-una-caja-real.md) Piloto del producto en una caja real (arranque y paralelo asistido de 2 cierres) | PILOTO OPERATIVO | 8 | — |

## Versión 2 · fuera de los sprints de la V1 (`DRAFT`)

Conforme a `DEC-17`, estas **17 unidades (52 puntos)** permanecen en estado `DRAFT` fuera del alcance de la V1. Las siete últimas salen de la V1 en la replanificación del 24/11/2026 porque la caja piloto del grupo 1 no las usa en su operación diaria: auditoría interna completa, inversiones, financiamientos recibidos y activos fijos.

| Unidad | Ciclo | Puntos |
|---|---|---|
| [SCRUM-91](unidades/SCRUM-91_cu-d11-3-generar-ros-y-registrar-su-envio-manual.md) CU-D11.3 Generar ROS y registrar su envío manual | DRAFT | 3 |
| [SCRUM-102](unidades/SCRUM-102_cu-d6-3-reestructurar-o-refinanciar.md) CU-D6.3 Reestructurar o refinanciar | DRAFT | 5 |
| [SCRUM-103](unidades/SCRUM-103_cu-d6-4-aplicar-medida-de-alivio.md) CU-D6.4 Aplicar medida de alivio | DRAFT | 3 |
| [SCRUM-104](unidades/SCRUM-104_cu-d6-6-recuperar-con-dacion-o-remate.md) CU-D6.6 Recuperar con dación o remate | DRAFT | 2 |
| [SCRUM-105](unidades/SCRUM-105_cu-d10-2-consultar-indicadores.md) CU-D10.2 Consultar indicadores | DRAFT | 3 |
| [SCRUM-108](unidades/SCRUM-108_cu-d4-4-multar-socio.md) CU-D4.4 Multar socio | DRAFT | 2 |
| [SCRUM-112](unidades/SCRUM-112_cu-d11-5-planificar-y-capacitar-en-prevencion.md) CU-D11.5 Planificar y capacitar en prevención | DRAFT | 2 |
| [SCRUM-113](unidades/SCRUM-113_cu-d10-5-guardar-instantanea-gerencial.md) CU-D10.5 Guardar instantánea gerencial | DRAFT | 2 |
| [SCRUM-126](unidades/SCRUM-126_cu-d8-7-elaborar-presupuesto-y-seguir-su-ejecuci.md) CU-D8.7 Elaborar presupuesto y seguir su ejecución | DRAFT | 5 |
| [SCRUM-127](unidades/SCRUM-127_cu-d8-6-liquidar-rol-de-pagos.md) CU-D8.6 Liquidar rol de pagos | DRAFT | 8 |
| [SCRUM-122](unidades/SCRUM-122_cu-d9-2-registrar-inversion.md) CU-D9.2 Registrar inversión | DRAFT | 3 |
| [SCRUM-125](unidades/SCRUM-125_cu-d9-3-registrar-financiamiento-recibido.md) CU-D9.3 Registrar financiamiento recibido | DRAFT | 2 |
| [SCRUM-123](unidades/SCRUM-123_cu-d9-4-registrar-activo-fijo.md) CU-D9.4 Registrar activo fijo | DRAFT | 3 |
| [SCRUM-124](unidades/SCRUM-124_cu-d15-4-depreciar-activos-fijos.md) CU-D15.4 Depreciar activos fijos | DRAFT | 2 |
| [SCRUM-119](unidades/SCRUM-119_cu-d14-1-planificar-y-ejecutar-auditoria.md) CU-D14.1 Planificar y ejecutar auditoría | DRAFT | 3 |
| [SCRUM-120](unidades/SCRUM-120_cu-d14-2-seguir-plan-de-accion.md) CU-D14.2 Seguir plan de acción | DRAFT | 2 |
| [SCRUM-121](unidades/SCRUM-121_cu-d14-3-revisar-cartera.md) CU-D14.3 Revisar cartera | DRAFT | 2 |
