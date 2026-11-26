# SICAFIN · Documento de Requisitos del Producto (PRD)

| Campo | Especificación |
|---|---|
| **Estado** | Línea base de producto vigente. |
| **Fecha de línea base** | `23 de noviembre de 2026` |
| **Responsable** | Pablo Criollo, Product Owner |
| **Fase** | Diseño → Construcción |

Este documento establece los requisitos de producto, el alcance funcional y no funcional, los controles regulatorios, los criterios de aceptación y la estrategia de entrega de la **Versión 1 (V1)** de SICAFIN. La estrategia de mercado y propuesta de valor residen en [VISION_DE_PRODUCTO.md](../10_producto/VISION_DE_PRODUCTO.md); las decisiones arquitectónicas en [ADR.md](ADR.md); el inventario de licencias en [LICENCIAS_TERCEROS.md](LICENCIAS_TERCEROS.md); el backlog operativo en Jira (`proyecto SCRUM`) con [SICAFIN_Product_Backlog.xlsx](../02_planificacion/SICAFIN_Product_Backlog.xlsx) como exportación y un [lote pendiente](../02_planificacion/CAMBIOS_PARA_JIRA.md); el marco regulatorio en [VERIFICACION_NORMATIVA.md](VERIFICACION_NORMATIVA.md); y los riesgos, validaciones y dependencias en [PENDIENTES.md](PENDIENTES.md).

---

## 1. Propósito y principio rector de la Versión 1

La Versión 1 tiene como objetivo habilitar a una caja de ahorro o caja comunal del Sector Financiero Popular y Solidario (SEPS) para registrar de manera íntegra sus operaciones de caja, contabilizarlas automáticamente por partida doble y generar sus reportes contables y regulatorios con trazabilidad auditable y evidencia de cada acción humana (`DEC-15`, `DEC-43`).

```text
Operaciones de caja  →  Contabilización automática  →  Reportería contable y regulatoria
```

**Principio de responsabilidad (`DEC-43`):** SICAFIN **facilita, organiza, valida, controla, documenta, traza y reporta**; nunca sustituye la atribución profesional ni asume responsabilidades legales de ningún cargo (`Usuario → Acción → Registro → Evidencia → Reporte`). Todo rechazo o alerta aplica parámetros versionados aprobados por una persona responsable con fuente normativa registrada; cualquier excepción permitida exige autorización humana auditada.

**Aplicación normativa (`DEC-44`):** Ante vacíos en la normativa específica de cajas (Codificación de la Junta de Política y Regulación Financiera y Monetaria Libro I, Sección XVI Arts. 304–319; `JPRF-F-2025-0154`; `JPRFM-2026-052-F`; `SEPS-2025-0148`; `SEPS-2025-0174` para grupos 1 y 2), el sistema parametrizado integra preceptos generales del sector financiero popular y solidario (`LOEPS` Art. 80; `COMYF` Arts. 163 y 442) y, supletoriamente, del Código Civil (ley ordinaria), aprobados siempre como parámetro institucional por el órgano competente de la caja.

---

## 2. Problema de negocio y objetivos V1

Las entidades destinatarias operan actualmente con personal reducido sobre herramientas heredadas obsoletas (`SAC2020`, sin cifrado de la información en reposo, con alta dependencia de proveedor único y sin controles de prevención de lavado) o mediante registros manuales desconectados de la contabilidad (`DEC-37`).

**Objetivos medibles de la V1:**
1. Sustituir la operación heredada garantizando continuidad contable exacta mediante migración controlada de saldos de apertura a fecha de corte (`DEC-20`, `DEC-21`).
2. Automatizar la contabilización transaccional bajo un plan de cuentas derivado del Catálogo Único de Cuentas (`CUC`, adoptado por decisión de diseño `DEC-45`) con inmutabilidad financiera (reversos sin borrado físico).
3. Incorporar controles normativos configurables de captación, crédito, tasas máximas, límites de concentración y prevención de lavado de activos (`SEPS-2025-0174`, `DEC-42`).
4. Proteger la información financiera y personal (`LOPDP`) garantizando que la base de datos se cifra en reposo y las comunicaciones internas de oficina operan cifradas y autenticadas.

---

## 3. Alcance por tipo de entidad

SICAFIN atiende tanto a **cajas comunales** como a **cajas de ahorro** supervisadas por la Superintendencia de Economía Popular y Solidaria (SEPS), diferenciando su régimen según el tipo de entidad configurado (`COMUNAL` o `AHORRO`, `DEC-62`):

| Criterio regulatorio | Caja comunal (`COMUNAL`) | Caja de ahorro (`AHORRO`) |
|---|---|---|
| **Vínculo común** | Geográfico: residencia en una sola comunidad, recinto o barrio legalmente reconocido. | Único gremio o institución, empleador común, grupo familiar o barrial, o socios de asociación/cooperativa no COAC. |
| **Evidencia en admisión** | Documento verificable de residencia en la localidad. | Documento de pertenencia y existencia legal del grupo. |
| **Ámbito geográfico** | Exclusivo dentro de su localidad. | Sin restricción territorial propia. |
| **Descuento por rol** | Poco frecuente; sujeto a los mismos topes legales. | Frecuente en empleador común; exige autorización escrita y tope ≤ 25 % de remuneración. |
| **Régimen operativo común** | Oficina única; operaciones exclusivas con socios (ahorro y crédito); misma contabilidad, prevención PLA, gobierno (asamblea, directivo, órgano de control), tasas y liquidación. | |

**Entidad piloto inicial (`DEC-14`):** Caja del grupo 1 por categoría de activos (activos ≤ USD 100.000) que migra desde `SAC2020`. Sus manuales corresponden a una caja de ahorro de vínculo barrial; el equipo formaliza su tipificación institucional definitiva previo al piloto con resolución o catastro de la SEPS (`PEN-51`).

---

## 4. Funciones operativas y mapeo a roles del sistema

En cajas pequeñas una misma persona suele desempeñar múltiples funciones. SICAFIN registra en bitácora la identidad del usuario y el rol operativo bajo el cual ejecuta cada transacción, evaluando incompatibilidades y controles de segunda persona (`DEC-29`, `DEC-31`).

Las funciones operativas descritas en la siguiente tabla —incluyendo las denominaciones de negocio **tesorero**, **auxiliar contable**, **analista financiero** y **gerente**— **mapean formalmente a los roles del sistema definidos en [SICAFIN_Matriz_de_Permisos.xlsx](../02_planificacion/SICAFIN_Matriz_de_Permisos.xlsx)**.

| Función operativa | Capacidades facilitadas por SICAFIN | Responsabilidad y decisión humana |
|---|---|---|
| **Cajero** | Turno con saldo esperado, comprobantes A4, acumulados de efectivo, exigencia de licitud y arqueo guiado. | Verificar identidad del socio, contar efectivo y declarar el arqueo. |
| **Tesorero** *(mapeado en Matriz)* | Movimientos caja–bóveda, órdenes de pago/ingreso, cuentas bancarias, inversiones permitidas y financiamientos. | Autorizar egresos dentro de su atribución y decidir colocación de liquidez. |
| **Contador** | Asientos automáticos, cuadre de auxiliares, cierres, conciliación, depreciación, estados y estructuras SEPS. | Definir criterio contable, aprobar asientos manuales, cerrar períodos y firmar estados. |
| **Auxiliar contable** *(mapeado en Matriz)* | Captura de asientos manuales, notas D/C y registro de activos fijos con validación de partida doble. | Preparar registros con soporte y someterlos a aprobación del contador. |
| **Analista financiero / Oficial de crédito** *(mapeado en Matriz)* | Solicitud, expediente, capacidad de pago, tabla de amortización con TEA, seguimiento de mora y propuesta de calificación. | Evaluar solvencia, garantías, recomendar concesión y gestionar cobranza. |
| **Órgano o comité de crédito** | Expediente consolidado, registro de votos y resoluciones. | Conceder o negar créditos y autorizar castigos de cartera. |
| **Oficial de cumplimiento** | Bandeja de alertas, perfil de riesgo, acumulados 30 días, formularios de licitud, borrador RESU y bitácora. | Analizar y calificar alertas, determinar operaciones sospechosas y remitir reportes UAFE. |
| **Auditor (órgano de control)** | Bitácora sellada verificable, reporte de excepciones de segunda persona y soportes contables. | Determinar alcance de auditoría, emitir informes y formular observaciones. |
| **Gerente / Administrador** *(mapeado en Matriz)* | Consulta de estado de cartera, estados financieros, alertas y resultado de cierres. | Dirigir la gestión operativa y proponer políticas o productos al órgano directivo. |
| **Representante legal** | Parámetros normativos versionados, estados financieros y constancias de cumplimiento. | Aprobar políticas dentro de atribuciones, autorizar excepciones y suscribir reportes SEPS. |
| **Secretario** | Registro de personas y socios, apertura de cuentas, sesiones, resoluciones y dignatarios. | Redactar actas y verificar documentalmente el vínculo común. |
| **Administrador del sistema** | Gestión de usuarios y roles, respaldos cifrados locales, actualizaciones y carga de saldos de apertura. | Otorgar accesos según autorización orgánica y ejecutar restauraciones validadas. |

El perfil de jefe de agencia queda excluido por restricción regulatoria de oficina única (`Art. 316 num. 4`).

### Personal mínimo requerido y suplencia temporal

- **Personal mínimo para operar con la política de segregación (`DEC-89`):** la matriz de permisos define **nueve roles de usuario** (`cajero`, `supervisor/tesorero`, `oficial de crédito`, `contador`, `secretario`, `representante legal`, `oficial de cumplimiento`, `administrador del sistema` y `auditor`) y **`23` pares de roles incompatibles** de separación estática de funciones según el modelo RBAC (no los impone una norma local de cajas). Al distribuir los nueve roles del sistema respetando esos `23` pares, operar todas las funciones segregadas requiere como mínimo **5 personas distintas** con usuario activo en el sistema (**4 personas distintas** si la auditoría la ejerce una persona externa o del órgano de control sin usuario propio en el sistema). En cajas con activos hasta `USD 100.000`, una misma persona puede acumular roles compatibles entre sí (por ejemplo, contador y administrador del sistema, o representante legal y supervisor/oficial de crédito) bajo revisión periódica de auditoría. El protocolo para cajas con menos personal que este mínimo consta en [PLAN_DE_PILOTO.md](../10_producto/PLAN_DE_PILOTO.md), [PLAN_DE_LANZAMIENTO.md](../10_producto/PLAN_DE_LANZAMIENTO.md) y `PEN-95`.
- **Suplencia temporal del oficial de cumplimiento (grupos 1 y 2 · `DEC-87`, aceptada por norma):**
  - *Por norma (`SEPS-2025-0174` Art. 24 num. 4 y Art. 25 inc. 3, aplicable a cajas de los grupos 1 y 2; marco común `JPRF-T-2025-0158` Arts. 2, 18 g), 20 r), 21, 22, 24 penúltimo inc. y 25):* ante ausencia temporal del oficial de cumplimiento, el representante legal asume sus funciones hasta por un término máximo de `30` días hábiles sin exigir aprobación previa ni aviso obligatorio. No se modela oficial suplente formal en V1 para grupos 1 y 2 (`DEC-90`).
  - *Registro y control del producto:* el sistema registra fecha de inicio y fecha de fin obligatorias, motivo, bitácora inalterable y cierre atómico del rol temporal por retorno del titular o revocación, aplicando el tope legal máximo de `30` días término. La suplencia la registra y la cierra el propio representante legal, sin aviso interno obligatorio. *(El órgano de control mantiene su rol de supervisión posterior sin bloquear la asunción legal.)*

---

## 5. Alcance funcional de la Versión 1

La Versión 1 prioriza el núcleo financiero, la contabilidad automática, la reportería básica, el cumplimiento PLA obligatorio, la verificación de la bitácora sellada (`DEC-16`) y la base operativa de seguridad desde el inicio. Comprende **100 elementos (84 historias y 16 tareas = 402 puntos)**, incluidas las tareas habilitantes `SCRUM-154` (`8` puntos), `SCRUM-155` (`13` puntos) y `U-02` (`8` puntos).

**Objetivo del Producto (Product Goal — V1):** Poner en operación productiva en una caja de ahorro o caja comunal del Ecuador la Versión 1 de SICAFIN, con ventanilla, ahorro, crédito, contabilidad automática, cumplimiento preventivo de lavado de activos, protección de datos y auditoría operando integrados en red local, validados mediante dos cierres mensuales consecutivos en paralelo con cero diferencias de saldos frente al registro actual y cumplimiento verificable de la normativa SEPS y UAFE vigente.

| Módulo funcional | Capacidades incluidas en V1 |
|---|---|
| **Socios y terceros** | Registro de personas y socios con debida diligencia y vínculo común verificado, consentimientos `LOPDP`, cuentas únicas de ahorro, baja y liquidación de haberes, órdenes judiciales, certificados/estados de cuenta; registro básico de empleados y proveedores. |
| **Caja y tesorería** | Apertura y cierre de turno, arqueos (ordinario y sorpresivo), depósito, retiro, cobro de cuota/cargo, desembolso, transferencia interna, notas D/C, órdenes de pago/ingreso, movimientos caja–bóveda, doble firma y reversos/anulaciones. |
| **Ahorro** | Productos de ahorro a la vista, cálculo de interés diario, capitalización mensual y detección de cuentas inactivas (plazo vigente de 12 meses de inactividad de cuenta). |
| **Crédito y cartera** | Productos y manual de crédito, solicitud, expediente, capacidad de pago, resolución registrada, garantías, concesión, desembolso y anulación, cobro, interés de mora por tramos, débito automático, cobranza, precancelación, calificación de cartera y otros activos de riesgo, provisiones y castigo. |
| **Contabilidad** | Plan de cuentas desde `CUC` (`DEC-45`), asientos automáticos/manuales, corrección por reverso, cuadre de auxiliares, cierres mensual y anual y conciliación bancaria. |
| **Reportería básica** | Balance general, estado de resultados, balance de comprobación, mayor general y libro diario; estados financieros con flujo de aprobación; estados de cuenta; generación manual de estructuras `SEPS`. |
| **Auditoría y control** | Verificación independiente de bitácora sellada y documentos (`SCRUM-118`) y sellado diario (`SCRUM-61`). |
| **Cumplimiento PLA mínimo** | Perfil del socio, listas y señales de alerta, acumulados móviles de 30 días, rechazo por tope USD 10.000 (umbrales vigentes de reporte y efectivo máximo), formulario de licitud (umbral mensual vigente de USD 5.000), bandeja del oficial, bitácora de revisión, borrador `RESU`/`NO RESU`, cálculo histórico de categoría por activos y alertas normativas. |
| **Gobierno mínimo** | Registro de sesiones (incluidas actas del Comité de Cumplimiento de 3 miembros, `DEC-93`), resoluciones, dignatarios, requisitos del cargo, designación y hechos con constancia ante ausencia definitiva del oficial de cumplimiento (avisos a SEPS y UAFE en 3 días término y reemplazo en 30 días término), suplencia temporal (`DEC-87`) y aprobación de parámetros/estados (`SCRUM-43`, `SCRUM-106`, `SCRUM-107`, `SCRUM-32`). |
| **Protección de datos** | Gestión de consentimientos, atención de solicitudes de derechos del titular dentro del plazo parametrizado (`15` días) respetando la retención legal vigente (`RGLOPDP Art. 9`, `DEC-69`), y registro de incidentes de seguridad con fecha de conocimiento, cuatro destinatarios, excepción de riesgo improbable (Art. 43) y tres plazos parametrizados (`5` días de término a Autoridad, SEPS y CSIRT; `3` días de término al titular afectado desde el conocimiento del riesgo; `2` días de término del encargado al responsable). *(La depuración o anonimización física automatizada tras vencer los 15 años legales queda fuera del alcance V1 y se documenta como procedimiento operativo.)* |
| **Operación y plataforma** | Capacidades transversales de arranque (`SCRUM-154`, `SCRUM-155`), inicio de sesión autenticado con expiración por inactividad y revocación inmediata, usuarios y roles por permisos, configuración institucional y catálogos, parámetros normativos versionados, respaldo cifrado en red local y medio físico externo (`SCRUM-139`), actualización controlada de versión, avisos de licencias de terceros (`DEC-88`) y carga inicial de saldos de apertura. |

---

## 6. Reglas normativas clave como comportamiento del sistema

**Definición única de «término» en SICAFIN (`DEC-92`):** conforme a la Disposición General Décima Octava del `COMYF` («solo se contabilizarán los días hábiles o útiles») y al artículo 35 del Código Civil (en los plazos de días útiles no se cuentan los feriados), cuando una norma o parámetro expresa un plazo en **término** (por ejemplo, término de `5`, `3`, `2`, `10` o `30` días), el conteo se realiza exclusivamente en **días hábiles**: lunes a viernes menos los feriados nacionales y locales que la caja registra en su calendario, que mantiene como dato sin cambiar el software. El sistema trae de fábrica los días de descanso de 2026 y 2027 según el Código del Trabajo; si falta un feriado, el plazo vence antes. Cuando la norma dice «plazo» (por ejemplo, plazo de un mes o `15` días), el conteo se realiza en días calendario.

Cada regla opera mediante parámetros versionados con fuente normativa registrada en [VERIFICACION_NORMATIVA.md](VERIFICACION_NORMATIVA.md):

| Regla de negocio / control | Comportamiento exacto de SICAFIN V1 |
|---|---|
| **Exclusividad de socios** | Bloquea operaciones de ahorro o crédito sin socio activo con vínculo verificado; cero captación de terceros. |
| **Lista cerrada de operaciones (`Art. 316`)** | Excluye cuenta corriente, cheques propios, reportos, TBC, inversiones no autorizadas, avales otorgados, corresponsales y sucursales adicionales. |
| **Topes de USD 10.000 (`DEC-42`)** | Rechaza abonos o movimientos acumulados a favor del socio que lleven el saldo o el acumulado al umbral vigente del RESU (inclusivo `≥`), y rechaza pagos o liquidaciones en efectivo ≥ límite máximo vigente en efectivo. Emite alerta sin retener fondos (`DEC-25`). |
| **Excepciones controladas al tope RESU** | **Capitalización de intereses (`DEC-75`):** el sistema acredita obligatoriamente el interés adeudado y genera alerta para retiro o transferencia posterior. **Desembolso de crédito (`DEC-76`):** si el neto lleva la cuenta al tope, el sistema desembolsa mediante transferencia o cheque de entidad del SFN (sin efectivo ≥ USD 10.000). |
| **Formulario de licitud y RESU** | Exige formulario antes de finalizar al alcanzar el umbral mensual vigente de licitud (`USD 5.000` mensuales en efectivo); genera borrador `RESU` dentro de los primeros `15` días del mes por operaciones en el plazo de un mes (Ley de Lavado Art. 58) o constancia `NO RESU` dentro del término de `10` días posteriores al fin de mes (Art. 59). |
| **Concentración del 5 % en ahorro y crédito** | Crédito limitado al 5 % de activos por socio en solicitud y concesión. Ahorro limitado al 5 % de depósitos con régimen de arranque configurable por mínimo de socios con saldo y mínimo de depósitos totales (`DEC-72`). |
| **Activos totales y activos fijos** | Alerta al superar USD 400.000 de activos calculando la categoría por activos (grupos 1, 2 o 3 cerrando el vacío literal entre USD 400.000,01 y USD 400.001, `DEC-73`); valida límite del 10 % en adquisiciones de activos fijos sobre el último balance aprobado. |
| **Tasas máximas y mora por tramos** | Rechaza al desembolsar cualquier crédito cuya TEA supere la tabla mensual BCE vigente por segmento; liquida mora únicamente sobre capital vencido según tramos de recargo de mora vigentes (5/7/9/10 %, `DEC-50`) sin anatocismo ni multas/comisiones (`DEC-49`). |
| **Imputación, calificación y castigo** | Imputa intereses antes que capital (`DEC-27`); calcula mora y propone calificación según la matriz de calificación aprobada por la caja (`DEC-48`); exige provisión 100 % y mora ≤ 3 años antes del castigo autorizado. |
| **Servicios gratuitos, aportes y seguro** | Servicios básicos gratuitos con catálogo de cargos bloqueado (`DEC-58`); aportes tratados como pasivo de ahorro (`DEC-46`); leyenda obligatoria de no cobertura COSEDE (`DEC-56`) en comprobantes y estados. |
| **Descuento por rol, gobierno y turnos** | Valida autorización escrita y límite del 25 % en descuento por rol; alerta si socios < mínimo vigente de 10 socios y en plazo de 5 días para registro de dignatarios; exige informe del órgano de control previo a aprobar estados; en grupos 1 y 2 admite la suplencia temporal del oficial de cumplimiento por el representante legal sin aprobación previa hasta por un término máximo de `30` días hábiles (`DEC-87`, `DEC-92`), con cierre atómico del rol temporal y recordatorios ante ausencia definitiva (`3` y `30` días término, `DEC-93`); un turno abierto por caja y cajero; doble firma y excepciones auditadas. |

---

## 7. Fuera del alcance de la Versión 1

### Diferido a la Versión 2 (`17` elementos en `DRAFT`, `52` puntos, `DEC-17`)
- Gestión automatizada completa de `ROS`, `ROS tentativo`, `NO ROS` y comité de cumplimiento en sistema (`SCRUM-91`, `SCRUM-112`).
- Refinanciación y reestructuración de créditos, dación en pago, remate y medidas generales de alivio (`SCRUM-102`, `SCRUM-103`, `SCRUM-104`).
- Indicadores gerenciales avanzados e instantánea gerencial (`SCRUM-105`, `SCRUM-113`), presupuesto (`SCRUM-126`), rol de pagos (`SCRUM-127`) y multas a socios (`SCRUM-108`).
- Planificación y ejecución de auditoría interna y externa, seguimiento de planes de acción y revisión periódica de cartera (`SCRUM-119`, `SCRUM-120`, `SCRUM-121`); inversiones permitidas y financiamientos recibidos (`SCRUM-122`, `SCRUM-125`); activos fijos y su depreciación (`SCRUM-123`, `SCRUM-124`).

### Capacidades futuras fuera del backlog actual
- Liquidación integral de la caja, gestión electoral, segundo factor de autenticación (`2FA`), ventanilla separada de la caja, depuración física automatizada post-retención LOPDP y módulo web de consulta para gerencia y órgano de control (visión posterior sujeta a priorización del Product Owner en [ROADMAP.md](../10_producto/ROADMAP.md)).

### Excluido del producto V1 / No automatizado
- Conexión directa en línea con servidores de la `SEPS`, `UAFE` o `SRI` (`DEC-02`): SICAFIN genera los archivos/estructuras; la revisión, firma y transmisión son responsabilidad humana.
- Migración de historial transaccional previo de `SAC2020`: el proceso carga únicamente saldos de apertura a fecha de corte (`DEC-20`).
- Automatización del diferimiento extraordinario `JPRFM-2026-051-F` (`DEC-71`), fondos mortuorios/ruedas/productivos (`DEC-70`) y retención automática de fondos (`DEC-25`).
- Operación multi-caja por instalación o multi-oficina (`DEC-01`, `Art. 316.4`).

---

## 8. Requisitos no funcionales V1 (resultados verificables)

Las decisiones técnicas de implementación residen en [ADR.md](ADR.md) y [LICENCIAS_TERCEROS.md](LICENCIAS_TERCEROS.md). A nivel de producto, la Versión 1 exige los siguientes resultados verificables:

| Aspecto | Resultado verificable obligatorio en V1 |
|---|---|
| **Operación simultánea y velocidad** | Hasta `5` estaciones registran operaciones a la vez en la red local de la oficina sin perder ni duplicar movimientos; registrar una operación tarda menos de `0,5 s` en el `95 %` de los casos con todas las ventanillas activas (`SCRUM-26`). |
| **Recuperación ante fallos eléctricos** | Si el equipo se apaga bruscamente a mitad de una operación, la información se recupera íntegra al reiniciar y la transacción interrumpida no deja registros a medias. |
| **Precisión monetaria** | Todos los cálculos financieros operan al centavo exacto sin errores de redondeo acumulados ni diferencias entre auxiliares y contabilidad. |
| **Confidencialidad y custodia de datos** | La base de datos se cifra en reposo y las comunicaciones en red local viajan cifradas; la clave de acceso se resguarda sin intervención manual y cuenta con recuperación dividida en dos custodios. |
| **Control de acceso y sesiones** | Cada usuario ingresa con credenciales protegidas; la sesión vence automáticamente por inactividad, bloquea el acceso tras alcanzar el límite configurado de intentos fallidos y se revoca de inmediato ante cierre o baja. |
| **Reportería e impresión** | Los reportes y comprobantes se emiten en formato PDF y hoja de cálculo listos para vista previa e impresión en hoja A4 con impresora de oficina estándar. |
| **Política de respaldos V1** | Respaldo cifrado automático hacia otro equipo de la red local y medio físico externo (`SCRUM-139`), verificable mediante restauración íntegra en un equipo alterno (`SCRUM-87`). Sin respaldo en la nube en V1. |
| **Conservación y privacidad** | Conservación unificada de `10` años en físico y `15` en digital (`DEC-69`); bitácora diaria inalterable con huella sellada verificable; atención de derechos y notificaciones dentro de los términos legales parametrizados (`LOPDP`). |
| **Licencias y avisos de terceros (`DEC-88`)** | Uso exclusivo de tecnologías gratuitas sin problemas de licencia ni costos recurrentes; avisos legales de terceros disponibles en el instalador y en la sección «Acerca de» del sistema. |
| **Parametrización e idioma** | Todo umbral, tasa, plazo o porcentaje regulatorio se actualiza sin tocar el software; toda la interfaz, los mensajes de error y los reportes se presentan en español de Ecuador con ortografía completa (`DEC-06`). |

---

## 9. Criterios de aceptación y métricas de éxito

El equipo valida la aceptación formal de la Versión 1 en la caja piloto mediante **operación en paralelo asistido durante ~8 semanas para cubrir dos cierres mensuales consecutivos**:

| Criterio de salida V1 | Medida de aceptación obligatoria |
|---|---|
| **Exactitud de saldos (`DEC-21`)** | Diferencia `0` en ahorro por socio, cartera por crédito y efectivo de caja durante los últimos `10` días hábiles del paralelo; toda discrepancia previa documentada con causa raíz. |
| **Cuadre contable de cierres** | Balance general y estado de resultados cuadran al centavo con los auxiliares contables en los **dos cierres mensuales**, sin ajustes manuales compensatorios. |
| **Dotación de personal y segregación** | Validación operativa de la distribución de roles con el personal disponible de la caja evaluadora (`PLAN_DE_PILOTO.md` §8 y `PEN-95`). |

**Metas operativas de referencia** (calibradas con la línea base de la caja piloto en [METRICAS.md](../10_producto/METRICAS.md)): cierre mensual ≤ `3` días hábiles; cuadre de turno ≤ `15` min; arqueos con diferencia ≤ `2 %` justificados al `100 %`; diferencias auxiliares/contabilidad = `0`; cumplimiento de plazos de reportes y excepciones justificadas = `100 %`.

---

## 10. Estrategia de construcción y entrega

- **Modalidad de entrega:** la caja piloto recibe la Versión 1 completa al término del piloto y paralelo validado.
- **Horizonte de ejecución (`DEC-82`):** **15 sprints de dos semanas** (`14` sprints de construcción + Sprint `15` de arranque piloto `SCRUM-88`), seguidos de **~8 semanas de operación en paralelo asistido** para completar dos cierres mensuales (horizonte total orientativo **~38 semanas** hasta producción).
- **Primer incremento funcional:** flujo vertical completo de ahorro (socio, cuenta, depósito, turno de caja, asiento automático, comprobante A4 y saldo), respaldado por `SCRUM-154`, `SCRUM-155` y `SCRUM-80` en el Sprint 1.
- **Hitos internos de integración:** Hito 1 (Sprint 6: flujo vertical ahorro), Hito 3 (Sprint 7: contabilidad nuclear; reportes básicos completados en Sprint 9), Hito 4 (Sprint 12: crédito completo con mora y provisiones), Hito 2 (Sprint 13: caja completa), Hito 5 (Sprint 14: cumplimiento, gobierno mínimo, LOPDP y estructuras SEPS) e Hito 6 (Sprint 15: carga inicial y arranque piloto). Ver [ROADMAP.md](../10_producto/ROADMAP.md).
- **Aseguramiento de calidad y revisión independiente:** cada entrega funcional cumple criterios de aceptación verificables, revisión cruzada entre productor y revisor y aprobación exclusiva del Product Owner (`DEC-07`).

---

## 11. Riesgos principales y estrategia de mitigación

| Riesgo identificado | Estrategia de mitigación en V1 |
|---|---|
| Alcance amplio validado al final del ciclo | Demostración continua en seis hitos internos y validación de dos cierres en paralelo asistido previo al corte definitivo. |
| Necesidad temprana de refinanciación/reestructuración en piloto | Validar frecuencia durante preparación del piloto; prioridad V2 ajustable por el Product Owner si resulta crítica. |
| Cambios regulatorios o vacíos normativos SEPS/JPRFM | Parámetros versionados por vigencia y fuente normativa (`DEC-44`, `DEC-78`) modificables sin recompilar el sistema. |
| Discrepancias de tasas en cartera piloto | Revisión previa de tasas y segmentos del manual de crédito de la caja frente a topes mensuales BCE antes de cargar apertura. |
| Contención al operar varias ventanillas a la vez | Prueba de operación simultánea con `5` estaciones (`SCRUM-26`) verificando tiempos menores a `0,5 s` en el `95 %` de los casos antes de escalar los módulos masivos. |
| Cajas pequeñas con menos personal que el mínimo segregado | Validación temprana en lista de revisión para cajas evaluadoras (`DEC-36`), protocolo de contingencia operativa (`PEN-95`) y evaluación en piloto (`PLAN_DE_PILOTO.md`). |
| Equipo compacto de dos integrantes | Segregación obligatoria entre productor y revisor/QA (`DEC-07`) y pruebas automatizadas de cada criterio de aceptación. |
| Desajuste inicial de velocidad estimada | Recalibración formal de capacidad tras concluir el Sprint 3 sin comprometer invariantes de calidad. |
