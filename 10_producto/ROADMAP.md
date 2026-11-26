# SICAFIN · Hoja de ruta del producto

Estado: **APPROVED** — Aprobado por Pablo Criollo (Product Owner) el `19/11/2026`
Fecha: `19/11/2026` · Horizonte V1: `15` sprints (`14` de construcción + Sprint `15` de arranque del piloto) + ~`8` semanas de operación paralela asistida (~`38` semanas totales orientativas hasta producción)

Fuente única de alcance y prioridades: Jira (`proyecto SCRUM`, `DEC-04`), conforme a `DEC-16`, `DEC-17` y `DEC-82`. La aplicación de esta replanificación en Jira y la actualización de su exportación figuran en el [lote pendiente](../02_planificacion/CAMBIOS_PARA_JIRA.md). Esta hoja de ruta proyecta el cronograma de ejecución; la velocidad empírica del equipo se calibrará al cierre del Sprint 3 y en cada revisión posterior bajo aprobación exclusiva del Product Owner.

**Objetivo del producto (V1).** Entregar a las cajas comunales y cajas de ahorro del Ecuador una plataforma única, segura y auditable para operar ahorro, crédito, contabilidad, tesorería, gobierno institucional, prevención de lavado y reportes regulatorios conforme a la normativa vigente de la SEPS, la JPRF, la UAFE y la LOPDP, validada mediante piloto operativo de dos cierres mensuales cuadrados.

**Alcance y esfuerzo real.** La Versión 1 comprende **100 elementos planificados** (`84` historias y `16` tareas = **`402` puntos**, incluidas las tareas habilitantes `SCRUM-154` de `8` puntos, `SCRUM-155` de `13` puntos y `U-02` de `13` puntos). Desde el Hito 1 la caja piloto opera un paralelo temprano sin efecto oficial de ahorro y caja (`DEC-35`). La construcción se ejecutará en **15 sprints** de dos semanas: **14 sprints de construcción (`28` semanas)** y el **Sprint 15 de arranque del piloto `SCRUM-88` (`2` semanas)**. Dado que la aceptación operativa exigirá dos cierres mensuales completos (`10` semanas de piloto), tras el Sprint 15 continuarán **~8 semanas adicionales de operación paralela asistida** antes del lanzamiento definitivo a producción y del inicio de la Versión 2 (**horizonte total orientativo: ~38 semanas desde F0**). La Versión 2 agrupa **17 elementos (`52` puntos)** en estado `DRAFT`.

## 1. Vista general

| Horizonte | Duración orientativa | Qué se ejecutará | Condición para avanzar |
|---|---|---|---|
| **Ahora** (previo a F0) | Antes del Sprint 1 | El equipo inicializará el repositorio de código; en paralelo Product Owner clasificará la caja piloto y levantará la línea base | Repositorio de construcción listo y Jira sincronizado (`LEEME.md` raíz) |
| **Construcción V1** (Sprints 1–14) | Semanas 1 a 28 | El equipo implementará la V1 en cinco hitos internos demostrables (Hitos 1, 3, 4, 2 y 5) desde especificaciones `APPROVED` | Revisión de cada sprint y cumplimiento de la Definición de Terminado |
| **Arranque de piloto** (Sprint 15) | Semanas 29 a 30 | El equipo cargará los saldos de apertura en la caja piloto (`SCRUM-88`, Hito 6) e iniciará el paralelo asistido | Conciliación inicial de saldos de apertura firmada |
| **Estabilización y go-live** (post-Sprint 15) | Semanas 31 a 38 (~8 semanas adicionales) | El equipo ejecutará operación paralela hasta completar dos cierres mensuales, atenderá defectos y conducirá sesión go/no-go | Criterios de salida de `PLAN_DE_PILOTO.md` y acta go/no-go (`PLAN_DE_LANZAMIENTO.md`) |
| **Después** (Versión 2) | Posterior al go-live V1 | Product Owner priorizará y el equipo implementará los `17` elementos V2 (`52` puntos) con el aprendizaje de producción | Cierre formal del lanzamiento V1 y aprobación de especificaciones V2 |

## 2. Ahora: condiciones de arranque del Sprint 1

Las **100 unidades de la V1** (`100` elementos planificados, incluido `U-02` con clave Jira `SCRUM-156`) ya cuentan con aprobación (`DEC-80`, `DEC-81`), el tablero Jira `SCRUM` está sincronizado con el plan y el régimen de arranque regulatorio del `5 %` está decidido (`DEC-72`). Antes de fijar el día `F0`, Software Architect habilitará únicamente el repositorio de construcción con rama principal protegida e integración continua.

En paralelo al arranque técnico, sin bloquear el inicio del Sprint 1:
- `Frontend Developer` implementará las pantallas directamente a partir de los requisitos y contratos aprobados, sin esperar maquetas estáticas (`ADR-002`, `DEC-78`).
- `QA Engineer` validará dentro del propio Sprint 1 que 5 estaciones operen a la vez sin perder ni duplicar operaciones y con tiempos menores a `0,5 s` en el `95 %` de los casos (`SCRUM-26`).
- El equipo formalizará la selección de la caja piloto, el levantamiento de línea base (`METRICAS.md`) y las entrevistas iniciales por rol (`VALIDACION_CON_USUARIOS.md`).

## 3. Calendario relativo hasta producción

**F0** corresponde al primer día hábil del Sprint 1. Cada sprint abarcará dos semanas calendario (`10` días hábiles). Los feriados nacionales reducirán la capacidad efectiva del sprint afectado sin desplazar el calendario base.

| Tramo | Semanas desde F0 | Inicio | Fin | Entregable programado |
|---|---|---|---|---|
| Sprint 1 | 1–2 | F0 | F0 + 13 días | Base técnica y acceso único seguro (`SCRUM-154`, `SCRUM-80`, `SCRUM-155`, `SCRUM-26`) |
| Sprint 2 | 3–4 | F0 + 14 días | F0 + 27 días | Seguridad base, usuarios/roles y unidad piloto contable (`SCRUM-37`) |
| Sprints 3–13 | 5–26 | F0 + 28 días | F0 + 181 días | Construcción progresiva de ahorro, contabilidad, crédito, prevención y caja completa |
| Sprint 14 | 27–28 | F0 + 182 días | F0 + 195 días | Estructuras SEPS (`SCRUM-92`), informe de calificación (`SCRUM-100`) y ADR-10 a ADR-13 (`SCRUM-27`) |
| Sprint 15 (piloto) | 29–30 | F0 + 196 días | F0 + 209 días | Carga de saldos de apertura y semanas 1–2 de operación paralela asistida (`SCRUM-88`) |
| Estabilización paralelo | 31–38 (~8 sem.) | F0 + 210 días | F0 + 265 días (orientativo) | Semanas 3–10 del piloto (`2` cierres mensuales), corrección de defectos y go-live V1 |

## 4. Plan de entregas V1 por sprints

Cifras verificadas contra las fichas y el plan de implementación. El lote pendiente define su aplicación en Jira. La velocidad prevista del equipo de dos personas se ubica entre **25 y 31 puntos por sprint**. En el **Sprint 1**, los **29 puntos** totales se planifican (`SCRUM-154` de `8` pts, `SCRUM-80` de `6` pts, `SCRUM-155` de `13` pts y `SCRUM-26` de `2` pts), reflejando la capacidad real consumida en las métricas de cierre (`METRICAS.md`).

| Sprint | Semanas | Objetivo de sprint (Sprint Goal) | Alcance planificado | Elementos V1 | Puntos V1 | Hito |
|---|---|---|---|---|---|---|
| 1 | 1–2 | Establecer la base operativa y el acceso único seguro a los datos, verificando operación simultánea en red local sin pérdida ni duplicación de operaciones | Base inicial (`SCRUM-154`), acceso único y cifrado con medición del costo de apertura (`SCRUM-80`), servicios compartidos (`SCRUM-155`) y operación simultánea en red local (`SCRUM-26`) | 4 | 29 | |
| 2 | 3–4 | Dejar el esquema definitivo generado y clasificado y habilitar acceso autenticado con usuarios y roles, consentimiento de datos personales sobre ese esquema | Cierre de hallazgos del modelo; generador del esquema, clasificación de disparadores y fecha operativa (`U-02`); inicio de sesión; usuarios y roles; consentimiento | 5 | 31 | |
| 3 | 5–6 | Poner en marcha la contabilización automática, la configuración de la caja y su oficina única, el registro de personas, el producto de ahorro y el plan de cuentas validado | Catálogo de errores; contabilización automática (`SD-C1`); institución y oficina única; catálogos externos; plan de cuentas; producto de ahorro; persona; desbloqueo y baja de usuarios | 8 | 31 | |
| 4 | 7–8 | Activar los controles previos a la operación de ventanilla: cajas, sesiones de órganos, requisitos del cargo, debida diligencia, turnos, doble firma, límites normativos y respaldo | Cajas y tipos de transacción; sesiones y resoluciones; requisitos del cargo; debida diligencia; abrir turno; doble firma; canales de pago; límites (`SD-C3`); prueba de respaldo (`SCRUM-87`); presentación de reportes | 10 | 31 | |
| 5 | 9–10 | Completar la admisión de socios, la designación del oficial de cumplimiento y los depósitos y retiros de ahorro con control preventivo de lavado en efectivo | Admisión de socio; posesión de dignatarios y oficial de cumplimiento; depósito y retiro; control de efectivo (`SD-C2`); otros reportes contables; listas y señales de alerta | 7 | 30 | |
| 6 | 11–12 | Cerrar el flujo vertical completo de ahorro con apertura de cuentas, arqueo de cierre, reversos, corrección contable, sellado diario de la bitácora y respaldo operativo según el uso | Apertura de cuenta de ahorro; cierre de turno con arqueo; reverso; corrección de asientos; sellado de bitácora; procesos programados; respaldo según el uso y restauración (`SCRUM-139`) | 7 | 29 | **Hito 1: flujo vertical de ahorro** |
| 7 | 13–14 | Consolidar el núcleo contable con asientos manuales, cuadre de auxiliares, intereses diarios y capitalización, y habilitar el versionado de parámetros normativos y el arranque de productos y expedientes de crédito | Asiento manual (`SCRUM-53`); cuadre de auxiliares (`SCRUM-55`); versionado de parámetros; cobro de cargo; devengamiento y capitalización; certificados y estados de cuenta; producto y expediente de crédito; actualización de versión | 10 | 30 | **Hito 3: contabilidad nuclear** (reportes básicos en Sprint 9) |
| 8 | 15–16 | Habilitar el cierre de período contable, la recepción y análisis de solicitudes de crédito, el cobro de cuotas, la cobranza y las transferencias entre cuentas | Cierre de período (`SCRUM-57`); manual y solicitud de crédito; capacidad de pago; cobro de cuota; cobranza; transferencia entre cuentas | 7 | 29 | |
| 9 | 17–18 | Completar los reportes contables básicos, la resolución de créditos en comité, la mora y débito automático, la precancelación, las políticas de riesgo y la conciliación bancaria | Resolución en comité; mora y débito automático; precancelación; políticas de riesgo y cumplimiento; conciliación bancaria; reportes contables básicos (`SCRUM-146`); compensación de reversos | 7 | 28 | *(Completa reportes básicos de Hito 3)* |
| 10 | 19–20 | Incorporar el movimiento de efectivo con bóveda, la concesión de créditos, la calificación y provisiones de cartera, la baja de socios, las órdenes de pago e ingreso, el arqueo sorpresivo y la marcación de cuentas inactivas | Movimiento de efectivo con bóveda (`SCRUM-49`); concesión de crédito; baja de socio; calificación y provisiones; órdenes de pago e ingreso; arqueo sorpresivo; cuentas inactivas | 8 | 29 | |
| 11 | 21–22 | Completar garantías, liquidación de haberes, cierre de ejercicio anual, reclasificación de grupo de la caja, órdenes judiciales y notas contables | Garantías; liquidación de haberes; empleados y proveedores; cierre de ejercicio; reclasificación de grupo; órdenes judiciales; notas de débito y crédito (`SCRUM-149`) | 7 | 26 | |
| 12 | 23–24 | Cerrar el ciclo integral de crédito con desembolso y castigo, junto con estados financieros formales, análisis de alertas, incidentes de seguridad y carga de apertura | Desembolso de crédito (`SCRUM-73`); estructuras de reporte; análisis de alertas; estados financieros (`SCRUM-93`); castigo; incidentes de seguridad; reglas de cumplimiento; carga de apertura | 8 | 30 | **Hito 4: crédito hasta desembolso, cobro y provisiones** |
| 13 | 25–26 | Cerrar la operación completa de caja con anulación de desembolso, generación del reporte de efectivo, derechos del titular de datos, registro normativo y verificación de bitácora | RESU con envío manual (`SCRUM-79`); otros activos de riesgo; derechos del titular; normas y obligaciones; verificación de bitácora; alertas de cumplimiento; anulación de desembolso (`SCRUM-152`); división territorial y tipos de relación (`SCRUM-33`) | 8 | 26 | **Hito 2: caja completa** |
| 14 | 27–28 | Cerrar cumplimiento, gobierno y reportes regulatorios mediante estructuras oficiales de la SEPS e informe de calificación | Estructuras de reporte SEPS y envío manual (`SCRUM-92`); informe de calificación (`SCRUM-100`); ADR-10 a ADR-13 (`SCRUM-27`) | 3 | 15 | **Hito 5: cumplimiento, gobierno y reportes SEPS** |
| 15 | 29–30 | Cargar saldos de apertura conciliados en la caja piloto e iniciar la operación paralela asistida hacia dos cierres mensuales cuadrados | Arranque de piloto en caja real (`SCRUM-88`) y primeras 2 semanas de paralelo | 1 | 8 | **Hito 6: carga de saldos y arranque de paralelo** |
| **Total V1** | | | | **100** | **402** | |

Los sprints `11` (26 puntos), `13` (26) y `14` (15) quedarán por debajo de la referencia de 29 puntos; esa holgura absorberá la corrección de defectos, la deuda técnica, el soporte del paralelo temprano y la preparación del piloto. Los sprints `2`, `3` y `4` planifican 31 puntos, en el límite superior del rango de 25 a 31 puntos por sprint, tras elevar `U-02` a 13 puntos (24/11/2026). Al elevar `SCRUM-139` a 8 puntos por el respaldo según el uso (`DEC-98`), `SCRUM-63` pasa al Sprint 7 y `SCRUM-52` y `SCRUM-143` al Sprint 10 (25/11/2026). Todo rebalanceo corresponderá al Product Owner.

### Secuenciación técnica de los hitos

El orden numérico de los hitos sigue el PRD (§10), mientras que la secuencia de demostración por sprint responderá a dependencias técnicas estrictas: `1 (Sprint 6) → 3 (Sprint 7, completado en Sprint 9) → 4 (Sprint 12) → 2 (Sprint 13) → 5 (Sprint 14) → 6 (Sprint 15)`.

- **Secuenciación del Hito 3 (contabilidad y reportes básicos):** el núcleo contable operativo concluirá en el **Sprint 7** (asiento manual `SCRUM-53`, corrección de asientos del Sprint 6 y cuadre de auxiliares `SCRUM-55`); el cierre mensual de período (`SCRUM-57`) ingresará en el Sprint 8, la consulta de reportes contables básicos (`SCRUM-146`) en el **Sprint 9** y los estados financieros formales (`SCRUM-93`) en el Sprint 12.
- **Secuenciación del Hito 2 (caja completa):** la caja completa cerrará en el **Sprint 13**, posterior al Hito 4, porque las operaciones finales dependen de capacidades construidas tras crédito y tesorería: la bóveda (`SCRUM-49`) entrará en el Sprint 10, las notas de débito y crédito (`SCRUM-149`) en el Sprint 11 y la **anulación de desembolso (`SCRUM-152`) en el Sprint 13** (dependiente de `SCRUM-73`, Sprint 12).
- **Auditoría en V1 (`DEC-16`):** la V1 entregará el sellado diario (`SCRUM-61`) y la verificación independiente de bitácora y documentos (`SCRUM-118`, Sprint 13); la planificación de auditorías, el seguimiento de planes de acción y la revisión de cartera pasarán a la V2.
- **Paralelo temprano (`DEC-35`):** desde el Hito 1 (Sprint 6) la caja piloto registrará en SICAFIN, sin efecto oficial, las operaciones de ahorro y caja de un grupo de socios, con soporte del equipo; el registro oficial seguirá en el método actual.
- **Designación de cumplimiento:** `SCRUM-106` (posesión de oficial de cumplimiento) precederá en el Sprint 5 a cualquier unidad emisora de alertas PLA (`SD-C2`, depósitos y retiros).

### Épicas de la versión 1

| Épica | Sprints |
|---|---|
| Plataforma técnica y decisiones de arquitectura | 1, 2, 3, 4, 5, 6, 7, 9, 12, 15 |
| Seguridad y configuración de la caja | 2, 3, 4 |
| Socios | 2, 3, 5, 6, 10, 11 |
| Gobierno institucional | 4, 5 |
| Productos y parámetros | 3, 4, 6, 7, 8, 9, 13 |
| Operación de ventanilla | 4, 5, 6, 7, 8, 10 |
| Supervisión de caja | 4, 6, 7, 13 |
| Contabilidad núcleo | 2, 6, 7, 8, 11 |
| Originación de crédito | 7, 8, 9, 10, 11, 12 |
| Prevención de lavado: efectivo, diligencia y RESU | 4, 13 |
| Reportes y emisiones | 5, 9, 12, 14 |
| Procesos programados | 3, 6, 7, 9, 11, 12 |
| Cartera, riesgo y provisiones | 8, 9, 10, 12, 13, 14 (reestructuración, alivio y dación pasan a V2) |
| Prevención de lavado: alertas, ROS y capacitación | 5, 12, 13 (ROS y capacitación pasan a V2) |
| Tesorería institucional, nómina y presupuesto | 9, 10, 11 (presupuesto y rol de pagos pasan a V2) |
| Auditoría y derechos de datos | 12 y 13 (verificación de bitácora en V1; auditoría interna completa en V2) |

### Entrega

La caja recibirá la Versión 1 completa en una única puesta en producción al concluir el piloto. Los hitos intermedios operarán internamente para demostración al Product Owner y usuarios piloto al cierre de cada sprint, sin desplegar versiones parciales en producción.

## 5. Después: piloto, estabilización, lanzamiento y versión 2

### Piloto, estabilización y lanzamiento de la V1

| Paso | Cuándo | Documento |
|---|---|---|
| Preparación de la caja piloto (parametrización, ensayo de carga, capacitación escalonada) | Sprints 13 y 14, en paralelo al cierre constructivo | `PLAN_DE_PILOTO.md` |
| Carga de saldos de apertura y arranque del paralelo | Sprint 15 (semanas 29–30 del programa; semanas 1–2 del piloto) | `PLAN_DE_PILOTO.md` |
| Operación paralela asistida y autónoma (2 cierres mensuales) con soporte | Semanas 31–38 del programa (~8 semanas adicionales; semanas 3–10 del piloto) | `PLAN_DE_PILOTO.md` |
| Decisión go/no-go y reemplazo del sistema anterior | Al cumplir criterios de salida tras el segundo cierre mensual (~semana 38) | `PLAN_DE_LANZAMIENTO.md` |

El soporte del equipo continuará activo durante todo el paralelo hasta la firma del acta go/no-go; ningún elemento de V2 iniciará construcción antes de estabilizar la Versión 1 en producción.

### Versión 2 (fuera de los sprints de la V1)

Conforme a `DEC-17`, comprende **17 elementos (`52` puntos)** con etiqueta `V2` en estado `DRAFT`. Product Owner definirá la secuencia de ejecución tras el lanzamiento de la V1 incorporando los aprendizajes del piloto.

| Capacidad | Elementos del backlog | Puntos |
|---|---|---|
| Gestión completa del ROS, ROS tentativo, NO ROS y comité de cumplimiento | SCRUM-91 | 3 |
| Plan anual y capacitación en prevención | SCRUM-112 | 2 |
| Reestructuración y refinanciación de créditos | SCRUM-102 | 5 |
| Medidas de alivio (diferimiento extraordinario se registra manual en V1) | SCRUM-103 | 3 |
| Dación en pago y remate | SCRUM-104 | 2 |
| Indicadores gerenciales | SCRUM-105 | 3 |
| Multas a socios | SCRUM-108 | 2 |
| Instantánea gerencial para las sesiones | SCRUM-113 | 2 |
| Presupuesto y seguimiento de su ejecución | SCRUM-126 | 5 |
| Liquidación del rol de pagos | SCRUM-127 | 8 |
| Planificación y ejecución de auditoría | SCRUM-119 | 3 |
| Seguimiento de planes de acción | SCRUM-120 | 2 |
| Revisión periódica de cartera | SCRUM-121 | 2 |
| Inversiones permitidas | SCRUM-122 | 3 |
| Financiamientos recibidos | SCRUM-125 | 2 |
| Activos fijos | SCRUM-123 | 3 |
| Depreciación de activos fijos | SCRUM-124 | 2 |
| **Total V2** | **17 elementos** | **52** |

Capacidades futuras fuera de backlog actual: segundo factor de autenticación (dato contemplado en el modelo físico) y ventanilla como entidad separada de la caja.

### Posteriores (visión sin compromiso)

| Capacidad | Situación |
|---|---|
| Contratos, correspondencia y transparencia | Permanecerán en visión de producto sujetos a priorización futura del Product Owner |
| Varias oficinas y perfil de jefe de agencia | Aplicarán únicamente ante eventual expansión fuera del régimen de oficina única |
| Servicios del Anexo 2 de tarifas, recaudación para terceros, corresponsales | Requerirán habilitación jurídica expresa |
| Más de una caja por instalación | Fuera de la topología V1 (`ADR-001`: una base por caja e instalación) |

## 6. Riesgos de la hoja de ruta

| Riesgo | Efecto | Mitigación futura |
|---|---|---|
| Demora en la inicialización del repositorio o CI | Desplazará el día F0 y el calendario relativo | Software Architect validará el repositorio de construcción previo a iniciar la planificación del Sprint 1 |
| Velocidad real inferior a 29 puntos (incluyendo `SCRUM-154` y `SCRUM-155` en Sprint 1) | Extenderá la construcción más allá de 14 sprints | Product Owner recalibrará la capacidad al cierre del Sprint 3 contabilizando los 29 puntos reales del Sprint 1 |
| Sprints 3 y 4 con 30 y 31 puntos en el límite de capacidad | Generarán acarreo parcial hacia el sprint siguiente | Product Owner reequilibrará los elementos aprovechando la holgura de los sprints 10, 11, 13 y 14 |
| Hito 2 (caja completa) concluye en el Sprint 13 después de crédito | Diferirá las pruebas integradas de notas y anulación de desembolso | El equipo demostrará flujos de ventanilla desde el Hito 1 (Sprint 6) con pruebas tempranas |
| `SCRUM-154` y `SCRUM-155` (21 de 29 pts del Sprint 1) incompletas al cierre del Sprint 1 | Bloqueará el inicio de las unidades funcionales en el Sprint 2 | Backend Developer y Software Architect ejecutarán el bloque único (`SCRUM-154 → SCRUM-80 → SCRUM-155 → SCRUM-26`) de forma prioritaria |
| Extensión del paralelo por descuadres contables heredados | Alargará las ~8 semanas de estabilización posteriores al Sprint 15 | QA Engineer y Contador ejecutarán ensayo de carga de saldos de apertura en Sprint 14 con conciliación previa firmada |
