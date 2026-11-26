# SICAFIN · Plan de lanzamiento de la versión 1

Estado: APROBADO, aprobado por Pablo Criollo (Product Owner) el 19/11/2026
Fecha: 19/11/2026 · Fase: Deploy

La versión 1 se entrega a la caja completa y en un solo corte productivo al concluir el piloto. El lanzamiento marca el momento en que SICAFIN pasa a ser el registro oficial de la caja y cesa el uso operativo del sistema heredado o libro manual. La decisión corresponde al Product Owner y al representante legal de la caja en sesión formal de go/no-go.

## 1. Checklist de lanzamiento

Cada punto exige responsable asignado y evidencia documental verificable. Un requisito sin evidencia se considera no cumplido.

### Producto y calidad

| ✓ | Punto | Responsable | Evidencia |
|---|---|---|---|
| ☐ | Los elementos V1 del plan vigente, incluidos `SCRUM-154`, `SCRUM-155` y `U-02` con su clave Jira asignada, cumplen la Definición de Terminado (técnica y regulatoria) y cuentan con aceptación del Product Owner | Pablo Criollo | Jira (proyecto `SCRUM`); acta de cierre de alcance |
| ☐ | Verificación integral en verde: pruebas automatizadas aprobadas al 100 %, compuerta de especificaciones aprobadas en `07_especificaciones_ia/` cumplida e integridad de la base de datos y de la bitácora de auditoría verificadas sin errores | Pablo Criollo y Denis Ruiz | Registro de verificación y acta de aceptación técnica |
| ☐ | Cero defectos de severidad crítica o alta abiertos al término del piloto | Denis Ruiz | Reporte de incidencias en Jira |
| ☐ | Notas de versión emitidas con alcance operativo de la V1 y parámetros regulatorios con valor de arranque debidamente documentados | Pablo Criollo | Documento de notas de versión |
| ☐ | Todos los criterios de salida del piloto cumplidos (`PLAN_DE_PILOTO.md`, sección 8) | Pablo Criollo | Informe de cierre del piloto firmado |

### Instalación, topología y seguridad

| ✓ | Punto | Responsable | Evidencia |
|---|---|---|---|
| ☐ | Equipo principal con Windows, almacenamiento dimensionado para 5 años de operación y respaldos, sin acceso a internet, y respaldo eléctrico ininterrumpido obligatorio conectado al equipo principal y al equipo de red local | Administrador del sistema de la caja | Ficha de hardware y prueba de respaldo eléctrico |
| ☐ | Estaciones de escritorio (hasta 5 usuarios operando a la vez) conectadas por red local cableada al equipo principal mediante comunicaciones cifradas y sesiones autenticadas con expiración por inactividad | Pablo Criollo | Prueba de conexión segura y autenticación desde cada estación |
| ☐ | Equipo principal instalado como único custodio de la base de datos cifrada, con clave protegida sin exposición en claro y clave de recuperación dividida en dos custodios con rotación verificada | Pablo Criollo y representante legal | Acta de custodia de claves y verificación de acceso seguro |
| ☐ | Impresora A4 configurada en ventanilla; comprobante de prueba impreso y legible | Denis Ruiz | Comprobante físico de prueba |
| ☐ | Fecha, hora y zona horaria sincronizadas desde el equipo principal como fuente de hora de la red local | Administrador del sistema | Registro de sincronización |
| ☐ | Versión compilada e identificador de despliegue registrados en bitácora | Pablo Criollo | Registro de versión instalada |

### Parametrización institucional y saldos

| ✓ | Punto | Responsable | Evidencia |
|---|---|---|---|
| ☐ | Datos de la institución registrados: tipo de entidad (comunal o de ahorro), grupo por activos, RUC, resolución de la SEPS y oficina única | Secretario | Registro en el sistema y documento de respaldo |
| ☐ | Parámetros normativos cargados con su fuente legal y resolución aprobatoria del órgano competente | Representante legal | Resolución institucional enlazada por parámetro |
| ☐ | Parámetros de política interna aprobados (montos de doble firma, testigo de arqueo, aprobación de asientos, depósito inicial, imputación, garante y régimen de arranque del 5 %) | Representante legal | Resolución del órgano directivo |
| ☐ | Productos de ahorro y crédito, tasas efectivas y cargos configurados dentro de topes vigentes | Contador y analista financiero | Ficha de productos validada |
| ☐ | Plan de cuentas adaptado del Catálogo Único de Cuentas y matriz contable validados | Contador | Firma de conformidad del contador |
| ☐ | Usuarios y roles asignados; incompatibilidades revisadas, dotación mínima verificada (al menos 5 personas distintas con auditoría o 4 sin auditor, o contingencia formal `PEN-95`) y excepciones de segunda persona formalizadas | Administrador del sistema y representante legal | Acta de asignación de roles |
| ☐ | Saldos de apertura cargados a la fecha de corte y conciliados al centavo contra la contabilidad | Contador y representante legal | Acta de carga inicial firmada |

### Capacitación

| ✓ | Punto | Responsable | Evidencia |
|---|---|---|---|
| ☐ | Cada usuario aprobó la capacitación presencial y el ejercicio práctico de su rol (`PLAN_DE_PILOTO.md`, sección 5) | Denis Ruiz | Lista de asistencia y ejercicios aprobados |
| ☐ | Guías rápidas impresas de una página por rol entregadas al personal | Denis Ruiz | Constancia firmada de recepción |
| ☐ | Al menos dos personas habilitadas saben ejecutar apertura y cierre de turno en caja (cobertura de ausencias) | Gerente de la caja | Ejercicio de contingencia operativa aprobado |

### Respaldo, recuperación y contingencia

| ✓ | Punto | Responsable | Evidencia |
|---|---|---|---|
| ☐ | Respaldo automático cifrado hacia equipo externo dentro de la red local y copia en medio físico externo activos y verificados (`SCRUM-139`, sin respaldo en la nube en V1), comprobando que ninguna copia queda en texto plano | Administrador del sistema | Configuración programada y primer respaldo validado |
| ☐ | Prueba de restauración completa en equipo alterno exitosa (datos íntegros y bitácora de auditoría sin rupturas) con confirmación del representante legal | Administrador del sistema y representante legal | Acta de prueba de restauración |
| ☐ | Respaldo final de solo lectura del sistema anterior o libros cerrado y custodiado | Administrador del sistema | Acta de custodia histórica |
| ☐ | Procedimiento de contingencia operativa sin energía o equipo impreso y socializado | Gerente de la caja | Procedimiento de contingencia impreso |

### Soporte y operación

| ✓ | Punto | Responsable | Evidencia |
|---|---|---|---|
| ☐ | Acuerdo de soporte, horarios de atención y niveles de severidad formalizados (`PLAN_DE_PILOTO.md`, sección 10) | Pablo Criollo | Acuerdo de soporte suscrito |
| ☐ | Acompañamiento presencial programado durante la primera semana de operación oficial | Pablo Criollo y Denis Ruiz | Calendario de sitio |
| ☐ | Procedimiento de actualización controlada documentado: respaldo cifrado verificado previo y cero turnos abiertos | Pablo Criollo | Manual de actualización |

### Comunicación y gobierno

| ✓ | Punto | Audiencia | Responsable |
|---|---|---|---|
| ☐ | Resolución del órgano competente que adopta oficialmente SICAFIN y establece la fecha de corte | Directiva y órgano de control | Representante legal |
| ☐ | Aviso a los socios sobre nuevo formato de comprobante, continuidad íntegra de saldos y aviso de no cobertura del seguro de depósitos | Socios | Gerente de la caja |
| ☐ | Comunicación interna con fecha de cambio, cierre definitivo del sistema anterior y contactos de soporte | Personal de la caja | Gerente de la caja |
| ☐ | Recordatorio formal de atribuciones: SICAFIN genera estructuras y RESU, pero la firma y envío ante SEPS y UAFE corresponden exclusivamente a los responsables designados | Contador, oficial de cumplimiento, representante legal | Pablo Criollo |

## 2. Criterios de go/no-go

La sesión de go/no-go la convoca el Product Owner al concluir la semana 10 del piloto (tras el segundo cierre mensual). Participan el representante legal, el contador, el oficial de cumplimiento, Pablo Criollo y Denis Ruiz. La decisión queda formalizada en acta.

| Criterio | Condición Go | Condición No-go |
|---|---|---|
| Saldos del paralelo | Diferencia cero en ahorro, cartera y efectivo durante los últimos 10 días hábiles; previas cerradas | Cualquier diferencia abierta sin causa identificada y conciliada |
| Cierres mensuales | Dos cierres mensuales completos cuadrados contra auxiliares sin ajustes manuales | Un cierre con descuadres o ajustes no conciliados |
| Defectos | Cero defectos críticos y altos abiertos | Cualquier defecto crítico o alto abierto |
| Evidencia completa | ≥ 99 % de operaciones con comprobante, usuario, rol, turno y soporte (`METRICAS.md`) | Evidencia completa por debajo del 99 % |
| Operación autónoma de usuarios | Todos los roles operan autónomamente sin solicitudes de soporte bloqueantes en la última semana | Dependencia de soporte para completar flujos ordinarios |
| Rendimiento y operación simultánea | Registrar una operación tarda menos de `0,5 s` en el `95 %` de los casos con todas las ventanillas activas, sin perder ni duplicar operaciones (`METRICAS.md`) | Tiempos por encima de `0,5 s` en operación simultánea o cualquier operación perdida o duplicada |
| Seguridad e integridad de la base | Bitácora de auditoría sin rupturas, integridad de datos verificada, custodia de claves en dos custodios y comunicaciones cifradas en red local comprobadas | Cadena de bitácora rota, fallo de integridad o brecha en custodia o cifrado |
| Respaldo en red local | Restauración completa probada desde respaldo cifrado en equipo externo de la red local y medio físico | Sin prueba exitosa de restauración |
| Parámetros normativos | Parámetros vigentes aprobados por órgano competente o inactivos con constancia | Control operativo activo sin resolución aprobatoria |
| Dotación mínima de personal | Al menos 5 personas distintas con auditoría interna (o 4 sin auditor) asignadas sin conflictos de incompatibilidad (`DEC-89`) | Menos personas que el mínimo requerido sin plan de contingencia formal aprobado (`PEN-95`) |
| Capacitación | Totalidad de roles en uso evaluados con ejercicio práctico aprobado | Algún rol operativo sin personal capacitado |
| Aceptación formal | Acta de aceptación firmada por representante legal, contador y Product Owner | Ausencia de firma de aceptación |

Con dictamen **go**, el cambio oficial se fija al primer día hábil del mes inmediato posterior al cierre mensual aprobado. Con dictamen **no-go**, el Product Owner registra las brechas, define el plan de remediación y reprograma la evaluación sin interrumpir la operación en el método actual. Si la causa del dictamen **no-go** es una dotación de personal inferior al mínimo de 5 personas (o 4 sin auditor), no se habilitan cuentas compartidas; se aplica el análisis pendiente en `PEN-95`.

## 3. Día del cambio

| Momento | Actividad |
|---|---|
| Último día hábil del mes previo | Cierre diario y cierre mensual en ambos sistemas; respaldo final de solo lectura del método anterior |
| Primer día hábil en producción | Verificación de saldos iniciales en SICAFIN; apertura de turnos en ventanilla con acompañamiento en sitio |
| Primera semana operativa | Cuadre diario acompañado y revisión breve al final de cada jornada |
| Cierre del primer mes oficial | Primer cierre mensual exclusivo en SICAFIN y contraste contra metas (`METRICAS.md`) |

## 4. Plan de reversa

Durante el primer mes de producción oficial se conserva el método anterior en modo solo lectura junto con su respaldo final certificado. Ante un defecto crítico que impida la continuidad operativa y no pueda resolverse en la misma jornada, el Product Owner y el representante legal resuelven conjuntamente la reversa documentada en acta y el traslado manual de las operaciones registradas en SICAFIN desde la fecha de corte con respaldo de sus comprobantes emitidos.
