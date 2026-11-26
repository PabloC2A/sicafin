# SICAFIN · Métricas de producto

Estado: APROBADO, aprobado por Pablo Criollo (Product Owner) el 19/11/2026
Fecha: 19/11/2026 · Fase: Operate

## 1. Principios de medición

- **Línea base:** se levanta en la caja piloto sobre su método actual durante el mes previo al arranque (`PLAN_DE_PILOTO.md`). Donde no exista bitácora previa, la medición se ejecuta mediante observación estructurada y hoja de control.
- **Metas de la V1:** representan los umbrales oficiales de desempeño del producto; se contrastan y calibran contra la línea base registrada en la caja piloto.
- **Fuente canónica:** registros operativos, contables y de auditoría del propio sistema SICAFIN (consultados en solo lectura) y seguimiento del tablero del proyecto en Jira. Ninguna métrica evalúa desempeño individual punitivo: miden la eficacia y confiabilidad del proceso.

## 2. Métricas de resultado

| Métrica | Definición | Línea base (piloto) | Meta V1 | Fuente de medición en SICAFIN |
|---|---|---|---|---|
| Tiempo de respuesta en ventanilla | Tiempo desde que el cajero confirma una operación hasta que recibe confirmación y comprobante | Cronometraje manual del registro actual | Registrar una operación tarda menos de `0,5 s` en el `95 %` de los casos con todas las ventanillas activas | Prueba de operación simultánea y medición en operación real con todas las estaciones activas (`SCRUM-26`) |
| Tiempo de cierre mensual | Días hábiles desde el último día del mes hasta el cierre formal del período | Fecha de entrega del balance mensual en el método actual | ≤ 3 días hábiles | Fecha de cierre formal del período contable frente al último día del mes |
| Tiempo de cuadre de caja | Minutos desde el inicio del cierre de turno en ventanilla hasta la confirmación del arqueo | Cronometraje manual del arqueo actual | ≤ 15 minutos por turno | Registro de inicio del cierre de turno en bitácora frente a la hora de confirmación del arqueo diario |
| Errores de cuadre de caja | Porcentaje de arqueos diarios con diferencia | Diferencias de caja anotadas durante el mes previo | ≤ 2 % de los arqueos; 100 % con justificación | Resultado de los arqueos diarios (faltante o sobrante) y su justificación registrada |
| Diferencias entre auxiliares y contabilidad | Cantidad de descuadres entre auxiliares y mayor al cierre | Ajustes contables manuales registrados en el mes | 0 al cierre mensual | Resultado del cuadre automático entre auxiliares y contabilidad en cada cierre |
| Reportes entregados a tiempo | Porcentaje de obligaciones regulatorias enviadas dentro de plazo | Fechas de envío ante SEPS y UAFE del último trimestre | 100 % | Calendario de obligaciones regulatorias frente a fechas de envío y acuses de recibo registrados |
| Operaciones con evidencia completa | Porcentaje de transacciones con comprobante, usuario, rol, turno, asiento y soporte cuando aplica | Muestra aleatoria de 50 operaciones previas | ≥ 99 % | Registro de transacciones, comprobantes y documentos de soporte adjuntos |
| Coincidencia con el método actual (piloto) | Días de operación paralela con diferencia cero en ahorro, cartera y efectivo | No aplica | 100 % en los últimos 10 días hábiles | Bitácora del piloto frente a saldos de ahorro, cartera de crédito y efectivo de caja |
| Alertas de cumplimiento atendidas en plazo | Porcentaje de alertas resueltas dentro del plazo institucional vigente | Sin registro automatizado previo | 100 % | Bandeja de alertas de prevención de lavado y cumplimiento (fecha de generación, revisión y decisión) |
| Excepciones a segunda persona | Excepciones registradas mensualmente con justificación y revisión | Sin registro previo | 100 % justificadas y revisadas por órgano de control | Registro de autorizaciones y excepciones en bitácora de auditoría |

Las métricas de cumplimiento miden completitud de revisión y trazabilidad; la calificación de cada alerta corresponde exclusivamente al oficial de cumplimiento.

## 3. Métricas de adopción

| Métrica | Definición | Meta durante el piloto | Fuente de medición |
|---|---|---|---|
| Usuarios activos por rol | Usuarios con al menos una sesión semanal por rol asignado | 100 % de los roles asignados | Registro de inicios de sesión frente a roles asignados |
| Cobertura de operaciones | Porcentaje de operaciones del método actual registradas en SICAFIN el mismo día | 100 % desde la semana 2 | Conteo diario en bitácora del piloto frente a transacciones registradas en el sistema |
| Autonomía operativa | Solicitudes de soporte por semana y por rol | Tendencia decreciente; cero bloqueantes en la última semana | Registro de incidencias del piloto |
| Uso autónomo de reportes | Reportes generados directamente por usuarios sin asistencia | Al menos los reportes contables básicos en cada cierre | Registro de reportes emitidos por el contador y demás usuarios |
| Reversos por error de registro | Reversos ejecutados por cada 100 transacciones | Tendencia decreciente; indicador de fricción de interfaz | Operaciones de reverso registradas frente al total de transacciones |
| Satisfacción por rol | Encuesta breve estructurada (1 a 5) al término de cada fase del piloto | ≥ 4,0 | Encuesta de usabilidad (`VALIDACION_CON_USUARIOS.md`) |

## 4. Métricas del proceso de desarrollo

| Métrica | Definición | Meta | Fuente |
|---|---|---|---|
| Velocidad real por sprint | Puntos de unidades terminadas bajo Definición de Terminado; en Sprint 1 comprende `SCRUM-26` (2 pts), `SCRUM-80` (6 pts), `U-00`/`SCRUM-154` (8 pts) y `U-01`/`SCRUM-155` (13 pts) = **29 puntos** | Calibración formal al cierre del Sprint 3; rango previsto 25 a 31 puntos | Jira (`SCRUM`) |
| Previsibilidad de sprint | Puntos completados / puntos comprometidos en planificación | ≥ 80 % | Jira (`SCRUM`) |
| Defectos escapados | Defectos detectados después de aceptar un elemento (en sprints posteriores, piloto o producción) | ≤ 1 por sprint; 0 críticos en piloto | Jira (defecto enlazado al elemento de origen) |
| Defectos en piloto por severidad | Conteo clasificado en crítica, alta, media y baja | 0 críticos; ≤ 3 altos resueltos antes de go-live | Bitácora de incidencias del piloto |
| Tasa de retrabajo | Elementos devueltos tras revisión de QA o Revisor Crítico | ≤ 10 % | Jira (`SCRUM`) |
| Compuerta de especificación | Porcentaje de unidades implementadas con criterios e invariantes verificados contra `07_especificaciones_ia/` | 100 % | Integración continua y revisión por unidad |
| Integridad y verificación del producto | Pruebas automatizadas aprobadas en su totalidad, base de datos íntegra, bitácora de auditoría sin rupturas y alineación con `02_planificacion/SICAFIN_Product_Backlog.xlsx` | 100 % en verde | Reporte de integración continua |
| Tiempo de ciclo | Días hábiles desde inicio de desarrollo hasta aceptación del Product Owner | ≤ 10 días hábiles | Jira (`SCRUM`) |

## 5. Ritmo de revisión

| Frecuencia | Alcance de revisión | Participantes |
|---|---|---|
| Cierre de cada sprint | Velocidad (incluidos puntos técnicos en Sprint 1), previsibilidad, defectos escapados y retrabajo | Pablo Criollo y Denis Ruiz |
| Semanal durante el piloto | Métricas de resultado y adopción; conciliación de diferencias del paralelo | Product Owner y referentes de la caja |
| Cierre del piloto (semana 10) | Consolidado integral frente a línea base y metas como insumo vinculante de go/no-go | Product Owner, representante legal y contador |
| Mensual en producción | Estabilidad operativa, tiempos de cierre y adopción sostenida | Product Owner |

## 6. Precisiones de medición

- **Inicio del cuadre de caja:** el tiempo de cuadre se mide desde el momento en que el cajero abre el cierre de turno en ventanilla hasta la confirmación del arqueo diario, excluyendo el tiempo inactivo entre la última transacción del día y la apertura formal del cierre.
- **Plazo de atención de alertas:** el parámetro de plazo máximo por alerta lo establece la política aprobada por la caja; mientras no exista valor paramétrico distinto, la medición reporta el tiempo transcurrido desde la generación de la alerta hasta la decisión del oficial de cumplimiento.
