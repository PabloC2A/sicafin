# SICAFIN · Visión de producto

Estado: APROBADO, aprobado por Pablo Criollo (Product Owner) el 19/11/2026
Fecha: 19/11/2026 · Fase: Discover · Responsable: Pablo Criollo, Product Owner

Este documento define la estrategia de producto de SICAFIN: el segmento del sector financiero popular y solidario (SFPS) al que atiende, su propuesta de valor frente a los sistemas heredados y los registros manuales, su filosofía de responsabilidad humana y su evolución entre la versión 1 y la versión 2. El detalle exhaustivo de requisitos funcionales, reglas normativas operativas y requisitos no funcionales reside en [`00_gobernanza/PRD.md`](../00_gobernanza/PRD.md).

## 1. Visión y Objetivo del Producto (Product Goal)

> **Visión:** Ser una plataforma integral de gestión financiera, contable y administrativa que facilite el trabajo de las personas mediante la automatización de tareas operativas, el control de procesos, la trazabilidad de la información y la generación de reportes confiables. SICAFIN complementa el trabajo humano, pero no reemplaza las funciones, responsabilidades, criterios profesionales ni atribuciones legales de ningún cargo.

> **Objetivo del Producto (Product Goal — V1):** Poner en operación productiva en una caja de ahorro o caja comunal del Ecuador la Versión 1 de SICAFIN, logrando que ventanilla, ahorro, crédito, contabilidad automática, cumplimiento preventivo de lavado de activos, protección de datos y auditoría operen integrados en red local, validados mediante dos cierres mensuales consecutivos en paralelo con cero diferencias de saldos frente al registro actual y cumplimiento verificable de la normativa SEPS y UAFE vigente.

## 2. El problema y el mercado SFPS

Las cajas de ahorro y las cajas comunales del Ecuador, reguladas por la Superintendencia de Economía Popular y Solidaria (SEPS) bajo la Codificación de Resoluciones de la JPRF (Libro I, Sección XVI) y las resoluciones SEPS-2025-0148 y SEPS-2025-0174, operan con equipos reducidos y herramientas que no garantizan integridad contable ni cumplimiento regulatorio:

- **Sistemas heredados descontinuados (como SAC2020 en Visual FoxPro):** mantienen datos de socios y saldos en archivos `.dbf` sin cifrado ni bitácora verificable, operan como aplicaciones monolíticas dependientes de un proveedor único y carecen de controles de prevención de lavado de activos.
- **Registros en cuadernos u hojas de cálculo (frecuente en cajas comunales):** separan la operación diaria de ventanilla de la contabilidad, provocan cierres mensuales lentos con errores de transcripción y dificultan la rendición ante la SEPS, la UAFE y el órgano de control.
- **Vacíos en la normativa reciente de cajas:** las reglas específicas dejan aspectos sujetos al estatuto o a decisiones del órgano directivo, por lo que una solución estándar de cooperativas traslada reglas improcedentes si no distingue la naturaleza jurídica de la caja.

SICAFIN atiende a ambos tipos de entidad bajo control de la SEPS mediante configuración institucional:

- **Caja comunal:** vínculo común geográfico (comunidad, recinto o barrio legalmente reconocido), operación circunscrita a esa localidad y transición frecuente desde registros manuales o libros de caja.
- **Caja de ahorro:** vínculo común gremial, institucional, laboral, familiar o barrial, con capacidad de descuento por rol de pagos (previa autorización escrita del socio y hasta el 25 % de la remuneración) y transición típica desde sistemas heredados.

El segmento inicial de adopción corresponde a una caja del **grupo 1** (activos hasta USD 100.000) que opera con SAC2020, cuya clasificación jurídica se valida contra su resolución de la SEPS durante la preparación del piloto.

## 3. Propuesta de valor

Frente a SAC2020 y a los controles manuales, SICAFIN entrega a la caja una plataforma financiero-contable propia de escritorio y red local con datos cifrados (`ADR-001`, `ADR-002`, `ADR-031`):

1. **Contabilización automática en origen:** cada transacción en ventanilla genera su asiento contable dentro de la misma transacción atómica, eliminando la transcripción manual entre caja y contabilidad.
2. **Cuadre diario y trazabilidad verificable:** control de efectivo por turno de cajero, arqueo por denominación y bitácora sellada con verificación criptográfica de integridad.
3. **Cumplimiento regulatorio parametrizable:** topes normativos, acumulados de efectivo, formulario de licitud y generación de estructuras SEPS/RESU gobernados por parámetros versionados con fuente legal y aprobador humano.
4. **Seguridad y soberanía operativa:** ejecución local en red de oficina sin dependencia de internet ni de un proveedor único, con acceso por roles y separación entre el equipo principal de datos y las estaciones de trabajo (`ADR-001`).

## 4. Filosofía del producto y cadena de responsabilidad

SICAFIN organiza, valida, controla, documenta, traza y reporta; **las personas deciden, aprueban, interpretan la norma y asumen la responsabilidad legal**.

```text
Usuario → Acción → Registro → Evidencia → Reporte
```

Toda operación nace de un usuario autenticado con un rol específico y queda respaldada por su evidencia documental. Cuando el sistema rechaza una operación o emite una alerta (por concentración de depósitos o señales de lavado de activos), ejecuta un parámetro aprobado por la caja con su fuente normativa; nunca decide sanciones, nunca retiene ni congela fondos y registra formalmente cualquier excepción autorizada por un responsable competente.

## 5. Principios estratégicos

| Principio | Implicación en el diseño del producto |
|---|---|
| Primacía de la persona | Ninguna pantalla aprueba créditos, resuelve alertas ni declara cerrados períodos de forma autónoma |
| Núcleo en ventanilla | El flujo operativo va de la caja a la contabilidad automática y de ahí a los reportes oficiales |
| Jerarquía normativa estricta | Prevalece la norma específica de cajas; en su silencio se integra norma del SFPS y solo supletoriamente el Código Civil |
| Parametrización versionada | Umbrales, tasas y plazos viven como parámetros con vigencia, fuente y resolución aprobatoria, nunca fijos en código |
| Operación exclusiva con socios | Toda operación de ahorro o crédito requiere socio activo con vínculo común verificado |
| Inmutabilidad contable | No existen borrados físicos; las correcciones se ejecutan mediante reversos o anulaciones formales auditables |
| Proporcionalidad de controles | Las cajas pequeñas permiten multi-rol por persona, registrando incompatibilidades y excepciones para el órgano de control |
| Propiedad local de los datos | Despliegue íntegramente en red local de la caja, con respaldo cifrado bajo custodia institucional |

## 6. Delimitación y mapa estratégico de actores

SICAFIN **no es** un portal de la SEPS ni de la UAFE (prepara archivos y registra envíos manuales realizados por los responsables), **no es** un sistema contable genérico ni una cooperativa en miniatura (restringe la operación a la lista cerrada del Art. 316 de la Codificación JPRF, sin cuentas corrientes, cheques propios ni multilocalidad), **no cobra** multas por mora ni comisiones prohibidas, y **no migra** el historial heredado (arranca con saldos de apertura conciliados a una fecha de corte).

En el diseño operativo de la caja, los roles se agrupan en cuatro frentes de decisión:

- **Operación diaria y liquidez:** Cajero y Tesorero ejecutan turnos, arqueos, depósitos, retiros, cobros, órdenes de pago/ingreso y custodia de bóveda dentro de sus límites de atribución.
- **Gestión crediticia:** Analista financiero y Órgano o comité de crédito evalúan capacidad de pago, garantías y conceden o niegan créditos y castigos.
- **Contabilidad y reporte:** Contador y Auxiliar contable revisan asientos automáticos, registran asientos manuales, concilian bancos, ejecutan cierres y firman estados financieros.
- **Gobierno, control y cumplimiento:** Representante legal, Gerente, Secretario, Oficial de cumplimiento, Auditor (órgano de control) y Administrador del sistema aprueban parámetros, verifican el vínculo común, analizan alertas, auditan la bitácora sellada y custodian la operación tecnológica.

La asignación completa de capacidades, reglas normativas y permisos por rol consta en [`00_gobernanza/PRD.md`](../00_gobernanza/PRD.md) y en [`02_planificacion/SICAFIN_Matriz_de_Permisos.xlsx`](../02_planificacion/SICAFIN_Matriz_de_Permisos.xlsx).

## 7. Evolución estratégica: Versión 1 → Versión 2

- **Versión 1 (100 elementos en Jira / 402 puntos, incluidas `U-00`/`SCRUM-154` y `U-01`/`SCRUM-155`):** entrega el núcleo financiero-contable completo indispensable para operar en producción con respaldo normativo y de control integral (socios, ahorro, ventanilla y bóveda, ciclo integral de crédito y provisiones, contabilidad completa, reportes básicos y estructuras SEPS, prevención de lavado en efectivo, alertas mínimas, RESU mensual, protección de datos y verificación de la bitácora sellada; la auditoría interna completa, las inversiones, los financiamientos y los activos fijos pasan a la V2).
- **Versión 2 (17 elementos / 52 puntos en `DRAFT`):** incorpora capacidades de gestión avanzada tras consolidar la operación núcleo en producción: módulo completo de ROS/ROS tentativo/NO ROS y comité de cumplimiento, capacitación preventiva, reestructuración/refinanciación, dación en pago y medidas de alivio, indicadores e instantánea gerencial, presupuesto, liquidación de rol de pagos y multas societarias.
- **Evoluciones futuras fuera de backlog:** segundo factor de autenticación, ventanilla separada de la entidad caja y vistas web de solo lectura para gerencia y órgano de control (habilitadas por la separación entre servicio y pantallas definida en `ADR-001`), así como servicios sujetos a habilitación normativa expresa.

Documentos relacionados: [`00_gobernanza/PRD.md`](../00_gobernanza/PRD.md), [`ROADMAP.md`](ROADMAP.md), [`METRICAS.md`](METRICAS.md), [`00_gobernanza/ADR.md`](../00_gobernanza/ADR.md) y [`00_gobernanza/DECISIONES.md`](../00_gobernanza/DECISIONES.md).
