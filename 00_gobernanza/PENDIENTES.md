# SICAFIN · Registro Formal de Riesgos, Validaciones y Dependencias Externas

Registro oficial de riesgos operativos, dependencias externas y validaciones pendientes del proyecto ([SICAFIN_SEGS.md](SICAFIN_SEGS.md), sección 20). Toda resolución aprobada se incorpora en [DECISIONES.md](DECISIONES.md) o [ADR.md](ADR.md) y su trazabilidad de cierre consta en [HISTORIAL.md](HISTORIAL.md).

**Estado:** no quedan decisiones abiertas del Product Owner. Ninguna fila de este registro bloquea el inicio del Sprint 1; cada una se cierra antes del sprint del módulo que la usa. Las decisiones vigentes están en [DECISIONES.md](DECISIONES.md) (`DEC-01` a `DEC-98`).

La validación legal y contable sigue los cuatro controles de `DEC-36`: fuente primaria con Registro Oficial y artículo, verificación cruzada contra el texto original, reglas como parámetros versionados y revisión periódica.

---

## 1. Validaciones sobre la caja piloto

| N.º | Dependencia o hallazgo | Acción requerida | Responsable |
|---|---|---|---|
| PEN-51 | Clasificación jurídica de la caja piloto | Validar mediante resolución SEPS o catastro si corresponde a caja de ahorro (`AHORRO`) o caja comunal (`COMUNAL`) y registrar su tipo institucional (`DEC-62`). | Product Owner y caja evaluadora |
| PEN-95 | Cajas con menos personas que el mínimo de segregación | Preguntar a cada caja evaluadora «¿Cuántas personas operan la caja y qué combinaciones de funciones son habituales?» y validar qué hacer cuando tiene menos de `5` personas (`4` sin usuario auditor) (`DEC-89`). RBAC ofrece una vía: pasar un par de separación estática a separación dinámica, es decir, la persona puede tener ambos roles pero no usarlos en la misma sesión. Pasar a dinámico uno solo de estos pares baja el mínimo a `4`: administrador del sistema con auditor, cajero u oficial de cumplimiento; o cajero con auditor u oficial de cumplimiento. Es una decisión del Product Owner con la caja evaluadora, y exige registrar qué roles activa cada sesión. | Product Owner y caja evaluadora |

---

## 2. Definiciones de producto, planificación e ingeniería

| N.º | Dependencia o definición | Resumen de acción requerida | Responsable |
|---|---|---|---|
| PEN-05 | Alcance futuro de contratos, correspondencia y transparencia | Determinar si estas capacidades presentes en la visión ingresan a futuras versiones del Product Backlog. | Product Owner |
| PEN-07 | Tratamiento contable de reverso tras cancelación | Verificar mediante contraste normativo cruzado IA (`DEC-36`) que el reverso de un pago que canceló un crédito restituye el estado vigente y sus asientos de reverso. | Verificación cruzada IA (`DEC-36`) |
| PEN-08 | Matriz contable de operaciones incorporadas | Parametrizar las cuentas de la matriz contable para transferencia interna, notas D/C, órdenes de pago/ingreso y anulación de desembolso desde el catálogo oficial CUC SEPS. | Software Architect y Verificación cruzada IA |
| PEN-13 | Solapamientos funcionales | Evaluar la unificación o delimitación estricta entre `HU009`/`HU011` y `HU010`/`HU067`. | Product Owner |
| PEN-14 | Diseño de formato de comprobante A4 | Definir disposición visual, numeración, copias y leyenda obligatoria de no cobertura COSEDE (`DEC-56`) para impresión A4. | Product Owner y Frontend Developer |
| PEN-16 | Prototipos visuales de referencia | Elaborar vistas de referencia para afinamiento estético; **no bloquea la implementación de pantallas**, que se construye directamente sobre los requisitos aprobados (`DEC-78`). | Frontend Developer |
| PEN-66 | Horizonte piloto y fecha de inicio (`F0`) | Confirmar continuidad de operación paralela (~8 semanas posteriores al Sprint 15 para 2 cierres mensuales; ~38 semanas totales) y fijar fecha `F0`. | Product Owner |
| PEN-67 | Preparación operativa del piloto | Seleccionar 1–2 cajas, calibrar metas en `10_producto/METRICAS.md`, validar mapeo de funciones a [SICAFIN_Matriz_de_Permisos.xlsx](../02_planificacion/SICAFIN_Matriz_de_Permisos.xlsx) y definir plazos operativos. | Product Owner con la caja piloto |
| PEN-68 | Despliegue en oficina y actualizaciones controladas | Definir procedimiento de instalación en oficina, entrega de actualizaciones incrementales controladas (`SCRUM-140`) y flujo de revisión cruzada previo a cada entrega (`DEC-07`). El detalle técnico de servicio y custodia reside en [ADR.md](ADR.md). Por `ADR-039`, la instalación genera la clave cruda de `256` bits y crea `caja.db` cifrada reconstruyendo `schema_completo.sql` sobre un archivo nuevo ya cifrado (la API de respaldo no copia de una base sin cifrar a una cifrada), con `PRAGMA auto_vacuum = INCREMENTAL; VACUUM;` después del esquema. | Pablo Criollo (Product Owner) |

---

## 3. Riesgos operativos y de trazabilidad previos a módulos afectados

| N.º | Riesgo o deuda abierta | Resumen de mitigación requerida | Responsable |
|---|---|---|---|
| PEN-96 | Apertura de la base cifrada con una herramienta externa | Comprobar que una copia cifrada de la base se abre con una herramienta gratuita externa compatible y conserva su integridad y sus registros, como salida de emergencia (`ADR-031`). Por `ADR-039` la herramienta debe aceptar **clave cruda** (`x'…'`, `64` hexadecimales) en modo SQLCipher 4 (`legacy=4`); `SCRUM-80` no lo cubrió y se comprueba antes del paralelo temprano del Sprint 6 (`SCRUM-139`). | Software Architect |
| PEN-70 | Hallazgos de procesos, permisos y trazabilidad | Resolver puntos abiertos de segregación de auditoría y trazabilidad de requisitos (ver desglose §3.1). | Software Architect y Product Owner |

### 3.1 Desglose de `PEN-70` (Procesos, permisos y trazabilidad)
- **Requisitos de protección de contraseñas (`RNF-04`):** Alinear la redacción de `RNF-04` con el estándar de protección de credenciales aprobado en [ADR.md](ADR.md), eliminando equivalencias impropias con esquemas heredados.
- **Matriz de permisos y segregación:** Conciliar acceso del auditor a alertas PLA (`CU-D11.2`), permisos de aprobación del supervisor (`SCRUM-127`, `SCRUM-148`–`152`), registro de actor externo frente a usuario para el órgano de control y reglas de registro de votación en `SCRUM-70`.
- **Trazabilidad documental:** Depurar referencias cruzadas entre `UR-10`, `14–17`, `20`, `23`, `38–40`, `44`, `RF-13`, `RF-22`, `RF-28` y sus elementos; validar plazo de 180 días en `SCRUM-94`; y deslindar bloqueo judicial (`HU030`, `HU062`, `HU044`, `HU064`) de retención PLA.

---

## 4. Dependencias de plan de cuentas y cobertura funcional

| N.º | Dependencia | Acción requerida | Responsable |
|---|---|---|---|
| PEN-74 | Brechas de cobertura normativa en backlog | Incorporar al análisis de refinamiento los criterios faltantes en PLA (debida diligencia reforzada, acuse RESU), reportes SEPS (acuse/corrección) y LOPDP (Art. 12, portabilidad, contratos con encargados). | Product Owner |

---

## 5. Dependencias normativas, tributarias y de fuentes primarias

Las reglas regulatorias y contables ingresan como parámetros versionados, catálogos oficiales CUC SEPS y verificación cruzada de fuentes primarias con IA bajo los cuatro controles de `DEC-36` ([VERIFICACION_NORMATIVA.md](VERIFICACION_NORMATIVA.md) §1), complementada con la lista de revisión para las cajas evaluadoras.

### 5.1 Validación contable, tributaria y parametrización (`DEC-36`)

| N.º | Dependencia | Detalle requerido | Responsable |
|---|---|---|---|
| PEN-28 | Contabilidad de intereses de cartera y ahorro | Definir dinámica contable parametrizada de cartera vencida no devengada (`1603`/`7109`), días de traslado, devengamiento diario y capitalización de ahorros. | Software Architect y Verificación cruzada IA (`DEC-36`) |
| PEN-32 | Tributos, IESS y nómina | Definir retenciones vigentes (SRI), IR, IVA, aportes IESS, corrección contable de `RF-18` (uso de `2501`) y alcance de `HU102`. | Verificación cruzada IA (`DEC-36`) y Product Owner |
| PEN-35 | Grupos 72 y 73 del CUC | Validar naturaleza contable de los grupos 72 y 73 contra el anexo oficial reformado del CUC SEPS. | Verificación cruzada IA (`DEC-36`) |

### 5.2 Validación normativa cruzada y decisiones de caja evaluadora (`DEC-36`)

| N.º | Dependencia | Detalle requerido | Responsable |
|---|---|---|---|
| PEN-40 | Saldos preexistentes en cuentas `1901–1903` y `1908` | Configurar el plan de regularización aprobado por la caja evaluadora (`DEC-41`). | Caja evaluadora |
| PEN-47 | Matriz de cuentas habilitadas (decisión de diseño) | Definir y validar con una caja evaluadora el listado de cuentas habilitadas compatibles con el `Art. 316`. Ninguna fuente normativa establece qué cuentas del CUC usa una caja (`SEPS-2022-0194` no incluye cajas); la matriz es una decisión de diseño (`DEC-45`) orientada a reportes y control interno. | Product Owner y Caja evaluadora |
| PEN-58 | Vigencia de disposiciones Reglamento LOEPS | Verificar contra fuente primaria (RO y artículos) normas tributarias, transitorias y derogadas del Reglamento LOEPS. | Verificación cruzada IA (`DEC-36`) |
| PEN-71 | Ajustes de crédito, gobierno y sigilo (`Libro I`) | Resolver catálogo de garantías, base `360`/`365`, asientos de castigo/recuperación, bienes adjudicados, quórum Art. 31/33 SEPS-0148 y sigilo (`COMYF Art. 354`). | Verificación cruzada IA (`DEC-36`) y Caja evaluadora |
| PEN-72 | Normas complementarias por validar | Validar vigencia de Res. JPRF N.º 8 frente a `DEC-27`, armonización entre conservación (`DEC-69`) y minimización/supresión `LOPDP`, y Ley de Comercio Electrónico. | Verificación cruzada IA (`DEC-36`) y Software Architect |

### 5.3 Entes de control (`SEPS` / `UAFE` / `JPRFM`) y controles `DEC-36`

| N.º | Dependencia | Detalle requerido | Responsable |
|---|---|---|---|
| PEN-93 | Disposiciones operativas de la SEPS para el catastro extraordinario (`JPRFM-2026-052-F`, Disp. Trans. Quinta) | La SEPS debe emitirlas hasta el 27/11/2026 y evaluar el proceso hasta el 30/01/2027. El plazo para las cajas ya está fijado por norma: el original venció el 20/11/2026 (12 meses desde la vigencia de `SEPS-2025-0148`) y el adicional de tres meses vence el 20/02/2027 (Código Civil Art. 33). Es un hecho externo: el sistema no lo calcula. | Product Owner |
| PEN-50 | Canal de reporte crediticio (`JPRFM-2026-033-F`) | Verificar publicación oficial SEPS sobre canal, formato y periodicidad antes de implementar integración. | Verificación cruzada IA (`DEC-36`) |
| PEN-60 | Consultas aclaratorias opcionales a SEPS | Documentar criterios de caja evaluadora sobre plan de cuentas por diseño (`DEC-45`), aplicación por referencia de parámetros secundarios PLA en grupo 3 (`0174` Disp. Gen. Quinta, `DEC-91`), fondos mortuorios/ruedas (`DEC-70`), régimen del 5 % (`DEC-72`) y cierre del vacío literal entre USD 400.000,01 y USD 400.001 (`DEC-73`). | Product Owner y Caja evaluadora |
| PEN-73 | Repositorio local de textos oficiales primarios | Incorporar en `Leyes/` los textos oficiales vigentes con número de RO aún faltantes (`COIP`, `DE 298`, `UAFE-DG-2026-0007`, `SEPS-2025-0215`, `SEPS-2026-0148`, `SEPS-2026-0080`, `SRI NAC-DGERCGC26-00000009`, `SPDP-2025-0030-R`, `Ley de Comercio Electrónico` y `JPRFM-2026-051-F`) antes de cargarlos en el registro normativo. (`SEPS-2025-0148`, `JPRFM-2026-052-F`, `JPRF-T-2025-0158`, `SEPS-IGT-INR-INGINT-2021-0038`, `SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345` y `SEPS-IGT-2025-0100` constan en `Leyes/` desde fuentes oficiales.) | Product Owner |
| V-03 / V-15 | Formato y canal técnico UAFE de RESU y NO RESU | Confirmar el formato de archivo y el canal técnico de envío vigentes de la UAFE (no constan en `Leyes/`). Los plazos legales están cerrados por norma (`DEC-68`: `RESU` en los primeros `15` días del mes con prórroga de hasta `3` días término si la UAFE la concede, Art. 58; constancia `NO RESU` en término de `10` días desde el fin de mes, Art. 59). | Verificación cruzada IA (`DEC-36`) y Caja evaluadora |
| V-14 | Estructuras oficiales SEPS para cajas (`Art. 316.2`) | Mantener estructuras parametrizadas basadas en segmento 5 (`DEC-78`) hasta que la SEPS publique estructuras específicas de cajas. | Product Owner |

---

## 6. Parámetros operativos de arranque sujetos a validación con la caja piloto

Conforme a `DEC-78`, estos valores operan como parámetros o configuración de instalación con valor inicial predefinido y se ajustan sin tocar el software:

| Parámetro o dato de instalación | Valor de arranque | Responsable de validación |
|---|---|---|
| Distribución física de la oficina: estaciones de trabajo, impresoras A4, respaldo local y protección eléctrica | Perfil base de oficina en configuración de instalación | Responsable de sistemas de la caja |
| Horario de cierre de turnos y procesos automáticos de fin de día | `17:00` (turnos) / `17:05` (cierre programado) | Gerencia de la caja |
| Plazo de inactividad de cuentas de ahorro | `12` meses sin movimiento | Estatuto social de la caja |
| Catálogo del campo 32 de estructura `C01` | Tabla `88` del catálogo externo oficial de la SEPS | Contador ante la SEPS |
| Custodios de la clave de recuperación de datos y prueba de restauración | Procedimiento del manual de instalación en dos custodios | Responsable de sistemas y **órgano de control** |
| Custodia de acta con huella raíz diaria de bitácora (`CU-D15.7`) | Registro en el acta mensual del **órgano de control** | **Órgano de control** |
