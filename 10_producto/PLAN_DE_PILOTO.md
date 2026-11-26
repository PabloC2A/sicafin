# SICAFIN · Plan de piloto

Estado: APROBADO, aprobado por Pablo Criollo (Product Owner) el 19/11/2026
Fecha: 19/11/2026 · Fase: Deploy · Elemento del backlog: SCRUM-88 (HU015), Sprint 15 (arranque del piloto integral; ~10 semanas desde ese arranque hasta go-live)

## 1. Objetivo

Comprobar en operación real que la versión 1 permite a la caja registrar todas sus operaciones, contabilizarlas de forma automática y emitir sus reportes contables y regulatorios con resultados conciliados con los registros oficiales verificados de la caja, antes de sustituirlo definitivamente.

El piloto valida el producto; no traslada responsabilidades legales ni operativas. Durante toda la operación paralela, el registro oficial de la caja sigue siendo el método actual hasta la firma del acta de aceptación y la decisión de go-live.

## 2. Alcance

| Incluye | No incluye |
|---|---|
| Todas las capacidades de la V1 empleadas en la operación ordinaria de la caja | Capacidades de la V2 |
| Carga de saldos de apertura conciliados a una fecha de corte | Migración del historial previo de SAC2020 o libros |
| Análisis funcional del sistema de referencia instalado en `dev_sicafin/SISTEMAS` | Uso de sus bases locales como fuente de apertura, línea base o resultado esperado del piloto |
| Operación paralela diaria con el método actual | Envío oficial a la SEPS o a la UAFE usando únicamente SICAFIN mientras dure el paralelo |
| Al menos dos cierres mensuales completos | Cierre anual de ejercicio, salvo coincidencia con el período del piloto |

## 3. Cajas piloto

El piloto contempla **una o dos cajas**: una caja de ahorro (para el perfil inicial se prevé una caja que opere con SAC2020, sujeto a confirmación en campo) y, de existir capacidad operativa, una caja comunal (que opera con cuaderno u hoja de cálculo). Cuando el piloto arranca con una sola entidad, se prioriza la caja de ahorro y la caja comunal ingresa en una segunda ola.

### Criterios de selección

| Criterio | Obligatorio | Justificación |
|---|---|---|
| Clasificación jurídica confirmada (comunal o de ahorro) y vínculo común documentado | Sí | Las reglas específicas de admisión y operación se activan según el tipo de entidad |
| Grupo 1 por activos (hasta USD 100.000) | Sí para primera ola | Corresponde al perfil de entidad inicial definido en la estrategia de producto |
| Representante legal y órgano de control dispuestos a aprobar parámetros y suscribir acta | Sí | Sin aprobación orgánica no entran en vigencia los parámetros normativos ni el cierre |
| Contador con disponibilidad para cuadrar el paralelo diario y mensual | Sí | El criterio principal de validación es la exactitud contable |
| Dotación mínima de personal para segregación de funciones | Sí | La operación completa exige al menos 5 personas distintas (o 4 si no se habilita el rol de auditor); ante una dotación menor rige el análisis de contingencia de `PEN-95` |
| Equipo principal con Windows, respaldo eléctrico ininterrumpido obligatorio y red local cableada | Sí | Requisito mínimo de operación continua y seguridad local |
| Registros oficiales vigentes y accesibles en la caja | Sí para operar con datos reales | El contador identifica y concilia las fuentes operativas y contables a una misma fecha de corte |
| Volumen operativo moderado (orientativo: 30 a 300 socios con cartera activa) | Recomendado | Ejercita flujos completos sin saturar el doble registro |
| Cartera de crédito activa con cobro de cuotas y casos de mora | Recomendado | Valida el motor de devengamiento, mora e imputación de pagos |
| Cercanía geográfica al equipo de desarrollo | Recomendado | Facilita soporte presencial en el arranque |

La selección la formaliza el Product Owner mediante acuerdo de piloto suscrito por el representante legal de la caja (alcance, duración, confidencialidad, tratamiento LOPDP de datos personales, sin costo ni obligación de compra).

### Fuentes de datos y evidencia

| Uso | Fuente |
|---|---|
| Entender funcionalidades, pantallas, reportes y formatos del sistema anterior | Instalación de referencia en `dev_sicafin/SISTEMAS`. Los archivos de datos de esa instalación tienen procedencia e integridad sin verificar. |
| Ensayar el flujo y comprobar cálculos de SICAFIN | Datos sintéticos o anonimizados y resultados esperados calculados de manera independiente a partir de reglas y parámetros vigentes aprobados por la caja. |
| Medir la línea base y preparar la apertura real | Registros oficiales que la caja identifica y entrega a una fecha de corte común. Pueden ser reportes o exportaciones de su instalación operativa, libros y auxiliares vigentes. El contador coteja ahorro y cartera con sus cuentas de control, efectivo con arqueos y saldos contables con el balance de comprobación, según el alcance de cada fase. |
| Preparar las plantillas de apertura | El equipo usa los reportes o exportaciones autorizados por la caja. Si el sistema actual carece de una exportación usable, se puede transcribir desde registros oficiales validados y conciliar de nuevo los totales antes de cargar. |

La caja identifica el origen y la fecha de corte de cada fuente en el acta de conciliación. Si faltan registros confiables o los saldos quedan sin conciliar, el equipo continúa con ensayos y difiere la apertura real hasta resolverlo. Si el sistema anterior y SICAFIN calculan distinto, el contador contrasta ambos resultados con los comprobantes, asientos y reglas aplicables, y documenta la resolución antes de aceptar el cuadre.

### Cláusula LOPDP de protección y conservación documental (`RGLOPDP Art. 9`)
- Todo entorno de ensayo, capacitación o prueba utiliza únicamente datos simulados o anonimizados de modo que no pueda identificarse a ningún socio titular.
- Durante la operación paralela en la caja piloto, el registro oficial de la entidad continúa siendo su sistema o libro actual; los datos personales cargados en SICAFIN residen exclusivamente en el equipo principal cifrado de la propia caja y el equipo de desarrollo no extrae ni conserva copias con datos identificables fuera de las instalaciones.
- Si al concluir el piloto la caja adopta SICAFIN como registro oficial, los datos personales, contables y de prevención quedan sujetos a la conservación documental obligatoria de 10 años en soporte físico y 15 años en soporte digital (`SEPS-2025-0174` Art. 53; `DEC-69`); su bloqueo, anonimización o eliminación solo procede una vez cumplida la finalidad y vencidos dichos plazos legales, conforme al `RGLOPDP Art. 9` (Decreto Ejecutivo 904, Registro Oficial Suplemento 435 del 13 de noviembre de 2023).
- Si la caja decide no continuar en producción tras el piloto, conserva su registro oficial vigente en su método actual y las copias temporales creadas en SICAFIN únicamente para el ensayo paralelo se eliminan de forma verificable o se anonimizan de manera irreversible conforme al `RGLOPDP Art. 9`, dejando acta firmada por el representante legal y el Product Owner.

## 4. Preparación (Sprints 13 y 14, en paralelo al cierre de construcción)

| Actividad | Descripción operativa | Responsable de la caja | Responsable del equipo | Evidencia |
|---|---|---|---|---|
| Línea base | Medir las métricas en la operación de la caja con registros oficiales y observación directa durante el mes de referencia (`METRICAS.md`) | Contador, cajero | Product Owner | Hoja de línea base firmada con fuentes y período |
| Inventario institucional | Productos de ahorro y crédito, tasas, cargos, plan de cuentas, usuarios y roles reales | Gerente, contador | Product Owner | Ficha de configuración |
| Parametrización normativa | Cargar topes, umbrales, tasas y controles de segunda persona con su fuente para aprobación orgánica en sesión | Representante legal, órgano competente | Product Owner | Resolución aprobatoria y registro en sistema |
| Usuarios y roles | Crear cuentas según estructura real; revisar incompatibilidades y verificar dotación mínima de personal | Representante legal | Administrador del sistema | Acta de asignación de roles |
| Ensayo de carga de saldos | Probar las plantillas de `SCRUM-141` con datos sintéticos o anonimizados y cotejar contra sus totales esperados | Contador | Arquitecto | Informe del ensayo y conciliación firmada |
| Instalación técnica | Configurar equipo principal, estaciones en red local, impresora A4, respaldo eléctrico ininterrumpido obligatorio y respaldo cifrado en red local | Administrador del sistema de la caja | Arquitecto / Backend | Lista de verificación de instalación (`PLAN_DE_LANZAMIENTO.md`) |
| Capacitación por rol | Ejecutar sesiones presenciales alineadas a la disponibilidad de módulos (sección 5) | Cada usuario | Denis Ruiz y Pablo Criollo | Registro de asistencia y ejercicio aprobado |

## 5. Agenda de capacitación por rol (alineada a disponibilidad real de módulos)

Sesiones presenciales breves sobre entorno de ensayo con datos anonimizados o simulados de la propia caja. Cada sesión concluye con un ejercicio práctico autónomo. La programación respeta la disponibilidad de módulos en construcción:

- **Cierre Sprint 12 – inicio Sprint 13 (módulos núcleo y crédito disponibles):** Cajero, Analista financiero, Secretario, Administrador del sistema, Auditor, Representante legal / Gerente y Tesorero.
- **Hacia el cierre del Sprint 13 (disponibilidad de RESU `SCRUM-79` y verificación integral de bitácora):** Oficial de cumplimiento (bandeja de alertas, acumulados y borrador RESU).
- **Hacia el cierre del Sprint 14 (estructuras SEPS `SCRUM-92` e informe de calificación `SCRUM-100`):** Contador, Auxiliar contable y Auditor (órgano de control).

| Rol | Contenido de la sesión | Duración orientativa | Ejercicio de cierre |
|---|---|---|---|
| Cajero | Turno, depósito, retiro, cobro de cuota y cargo, comprobante, formulario de licitud, rechazos por tope, arqueo | 2 sesiones de 2 h | Turno completo con 15 operaciones y arqueo cuadrado |
| Tesorero | Movimientos caja–bóveda, órdenes de pago e ingreso y cuentas bancarias | 1 sesión de 1,5 h | Registrar ingreso/egreso a bóveda y una orden de pago |
| Contador / auxiliar contable | Asientos automáticos y manuales, cuadre de auxiliares, cierre de período, conciliación bancaria y estructuras SEPS (cierre Sprint 14) | 3 sesiones de 2 h | Cierre mensual de ensayo con emisión de estructura SEPS |
| Analista financiero | Solicitud, expediente, capacidad de pago, comité, concesión, desembolso, cobranza y calificación | 2 sesiones de 2 h | Ciclo de un crédito desde solicitud hasta primer cobro |
| Oficial de cumplimiento | Perfil del socio, acumulados, análisis y cierre de alertas, borrador RESU manual (cierre Sprint 13) | 1 sesión de 2 h | Analizar y resolver tres alertas y generar borrador RESU |
| Representante legal / gerente | Aprobación de parámetros, firmas, excepciones de segunda persona, confirmación de restauraciones | 1 sesión de 1,5 h | Aprobar un parámetro con su fuente y revisar excepciones |
| Secretario | Personas, socios, verificación de vínculo común, apertura de cuentas, sesiones y resoluciones | 1 sesión de 2 h | Admitir un socio y registrar resolución en sesión |
| Administrador del sistema | Usuarios y roles, incompatibilidades, custodia de claves de recuperación, respaldo cifrado en red local y restauración | 1 sesión de 2 h | Ejecutar respaldo cifrado y restauración verificada |
| Auditor (órgano de control) | Verificación de bitácora sellada, excepciones de segunda persona, trazabilidad y reportes de soporte | 1 sesión de 1 h | Comprobar integridad de sello diario y revisar excepción |

## 6. Línea de tiempo y fases del piloto

### 6.1 Paralelo temprano de ahorro y caja (Hito 1, Sprint 6)

Desde la aceptación del Hito 1, la caja piloto registra en una instalación separada de SICAFIN las operaciones de ahorro y caja de un grupo acotado de socios, con soporte del equipo. El método actual conserva el registro oficial, la custodia del efectivo y la emisión de comprobantes y reportes oficiales.

- **Entrada.** El Product Owner y la caja acuerdan el grupo, la fecha de corte, los responsables y las operaciones incluidas. El contador firma la base de comparación de saldos de ahorro y efectivo de apertura con las fuentes de la sección 3. El equipo verifica el flujo habilitado y una restauración cifrada. Se ensaya primero con datos simulados o anonimizados. Para usar datos de operación real rigen el acuerdo de piloto, los controles de acceso y la custodia local descritos en la sección 3.
- **Operación.** El cajero replica, después del registro oficial, la apertura de cuentas, depósitos, retiros, reversos y arqueos que el incremento soporta. Si falta una capacidad que afecta el saldo (por ejemplo, devengo o capitalización al inicio), el contador registra su efecto por separado y compara únicamente períodos y operaciones equivalentes. La carga integral de apertura corresponde a `SCRUM-141`, prevista para el Sprint 12. Si la base inicial del grupo no puede establecerse y conciliarse mediante un flujo habilitado, se continúa con ensayos hasta contar con ella.
- **Cuadre.** Al cierre de cada jornada, el contador coteja en centavos el saldo por cuenta, el efectivo por turno y los movimientos frente a sus asientos, incluyendo partida doble, reversos y ausencia de duplicados. Conserva la fecha operativa, los totales, las diferencias y su resolución. Ante una diferencia financiera sin explicar, el equipo pausa el flujo afectado, registra la incidencia y repite el caso antes de reanudarlo.
- **Transición.** El Product Owner revisa con el contador la evidencia y los defectos antes del arranque integral. En el Sprint 15 se realiza una carga de apertura conciliada para el piloto integral. Los datos y cuadres del paralelo temprano sirven como evidencia de validación y los dos cierres mensuales de aceptación se cuentan desde el piloto integral.

### 6.2 Piloto integral desde el Sprint 15

Duración orientativa del piloto integral: **10 semanas** (dos cierres mensuales completos), articuladas con el calendario maestro de `ROADMAP.md`:

| Fase del piloto | Ventana del piloto | Alineación con `ROADMAP.md` | Actividad principal |
|---|---|---|---|
| **Arranque e inicio de paralelo asistido** | Semanas 1–2 | **Sprint 15** (semanas 29–30 desde F0) | Carga de saldos de apertura a fecha de corte (último día del mes), conciliación firmada por contador y representante legal, e inicio de doble registro asistido en sitio |
| **Continuación de paralelo asistido y primer cierre** | Semanas 3–5 | **Semanas 31–33** (post-Sprint 15, soporte de estabilización) | Doble registro diario acompañado; cuadre al final del día; ejecución del **primer cierre mensual** (fin de semana 5) y cotejo de estados financieros |
| **Paralelo autónomo** | Semanas 6–9 | **Semanas 34–37** (post-Sprint 15, soporte de estabilización) | La caja opera de manera autónoma; el equipo atiende incidencias de estabilización en soporte continuo |
| **Segundo cierre mensual y evaluación go/no-go** | Semanas 9–10 | **Semanas 37–38** (cierre antes de go-live V1) | Ejecución del **segundo cierre mensual**, contraste de auxiliares y balance, cálculo final de métricas (`METRICAS.md`) y reunión go/no-go (`PLAN_DE_LANZAMIENTO.md`) |

El Sprint 15 cubre formalmente la carga de saldos y las primeras dos semanas de paralelo asistido; las ~8 semanas restantes del paralelo continúan bajo esquema de soporte y estabilización antes del reemplazo definitivo en producción y antes de iniciar la V2.

## 7. Operación en paralelo con el método actual

- **Registro doble en el día:** cada operación se registra en el método actual (registro oficial vigente durante el paralelo) y en SICAFIN dentro de la misma jornada.
- **Cuadre diario:** al cierre del turno y del día, el contador compara saldos de ahorro por socio, cartera por crédito y efectivo en caja. Toda diferencia se documenta en la bitácora del piloto clasificando su origen: error de digitación, diferencia de regla paramétrica, error heredado o defecto de software.
- **Corrección e inmutabilidad:** los errores operativos en SICAFIN se corrigen únicamente mediante reversos o anulaciones formales (nunca borrado físico). Los defectos de software ingresan al flujo de incidencias (sección 10) y las diferencias de regla se escalan al Product Owner y al órgano competente de la caja.
- **Reportes regulatorios durante el paralelo:** las entregas oficiales ante SEPS y UAFE se realizan con base en el método actual; SICAFIN genera los mismos reportes y archivos para contraste de exactitud.
- **Cajas comunales sin sistema previo:** el contraste diario se realiza contra cuadernos, libros auxiliares y arqueo físico de efectivo.

## 8. Criterios de salida

| Criterio | Medida | Umbral de aceptación |
|---|---|---|
| Saldos conciliados | Diferencia diaria en ahorro por socio, cartera por crédito y efectivo frente a registros oficiales verificados | Cero en los últimos 10 días hábiles. Si la fuente oficial contiene un error, la caja lo resuelve y documenta por su procedimiento antes de aceptar el cuadre. |
| Cierres mensuales cuadrados | Balance general y estado de resultados frente a auxiliares | Cuadran en los dos cierres mensuales completos sin ajustes manuales |
| Defectos graves | Defectos abiertos de severidad crítica o alta | Cero abiertos |
| Evidencia completa | Transacciones con comprobante, usuario, rol, turno y soporte | ≥ 99 % (`METRICAS.md`) |
| Respaldo probado | Restauración verificada de un respaldo cifrado en otro equipo | Al menos una prueba exitosa con datos y bitácora íntegros |
| Usuarios autónomos | Operación de cada rol sin asistencia presencial | Sin solicitudes de soporte bloqueantes durante la última semana |
| Dotación mínima de personal | Personas distintas cubriendo los roles activos sin conflictos de incompatibilidad (`DEC-89`) | Al menos 5 personas distintas con auditoría interna (o 4 si no se habilita el rol de auditor). Si la caja cuenta con menos del mínimo, se detiene el pase a producción y se aplica la contingencia de `PEN-95` (reorganización formal de cargos o decisión del Product Owner) |
| Aceptación formal | Acta de cierre y aceptación del piloto | Firmada por representante legal, contador de la caja y Product Owner |

De incumplirse algún umbral al término de la semana 10, el piloto se prorroga un mes adicional con plan de remediación específico antes de nueva evaluación go/no-go. En cajas cuya estructura real no alcance la dotación mínima de 5 personas (o 4 sin auditor), no se fuerza la operación con usuarios compartidos: el caso queda sujeto al tratamiento de `PEN-95` antes de autorizar la salida a producción.

## 9. Riesgos del piloto

| Riesgo | Probabilidad | Impacto | Mitigación |
|---|---|---|---|
| Sobrecarga del personal por doble registro | Alta | Alto | Acompañamiento presencial en semanas 1–2; arranque tras cierre mensual; organización por turnos diarios |
| Saldos de apertura sin fuente oficial o con inconsistencias | Media | Alto | Identificar fuentes en la caja, ensayar en Sprint 14 y exigir conciliación firmada antes del arranque. Mantener el ensayo si la caja todavía no puede validar la apertura. |
| Retraso en aprobación orgánica de parámetros | Media | Alto | Presentación anticipada al órgano directivo en Sprint 13; controles sin resolución aprobatoria quedan inactivos y trazados |
| Parámetros regulatorios con valor de arranque | Media | Medio | Aislamiento paramétrico versionado; la caja registra su criterio vigente con trazabilidad documental |
| Dotación de personal inferior al mínimo de segregación | Media | Alto | Verificación en la entrevista inicial (`DEC-36`); si la caja tiene menos de 5 personas (o 4 sin auditor), se documenta y escala mediante `PEN-95` antes de comprometer la salida a producción |
| Curva de aprendizaje o baja familiaridad digital | Media | Medio | Capacitación práctica por rol, guías impresas de una página y asistencia en sitio |
| Falla eléctrica o de hardware durante la jornada | Media | Medio | Respaldo eléctrico ininterrumpido obligatorio en equipo principal y equipo de red, respaldo cifrado en red local y contingencia impresa |
| Defecto que altere saldos contables o auxiliares | Baja | Crítico | Cuadre diario obligatorio, mantenimiento del método actual como oficial y corrección prioritaria en el día |
| Exposición de datos personales de socios | Baja | Alto | Acuerdo de confidencialidad, cifrado de datos en reposo y custodia segura de claves en dos custodios, con datos de ensayo anonimizados |

## 10. Soporte durante el piloto

| Canal | Cobertura | Propósito |
|---|---|---|
| Acompañamiento presencial en sitio | Semanas 1 a 2 (Sprint 15) y cierres mensuales | Carga inicial, arranque operativo y cuadres iniciales |
| Soporte remoto (teléfono / mensajería) | Horario operativo de la caja (semanas 1 a 10) | Resolución de dudas operativas y reporte inmediato de fallos |
| Bitácora de incidencias | Continua durante las 10 semanas | Registro trazable de cada evento con fecha, rol, evidencia y severidad |
| Reunión semanal de seguimiento | 30 minutos semanales | Revisión de cuadres, defectos corregidos y estado de métricas |

| Severidad | Definición | Compromiso de respuesta |
|---|---|---|
| Crítica | Saldos alterados, pérdida de datos o bloqueo total de operación | Atención en el mismo día; corrección antes de reanudar |
| Alta | Operación frecuente impedida sin vía normal | Solución alternativa en 1 día hábil; corrección definitiva inmediata en fase de estabilización |
| Media | Operación posible mediante procedimiento alterno documentado | Registro en Product Backlog y atención según prioridad del Product Owner |
| Baja | Ajustes menores de texto o presentación | Registro en Product Backlog |

Los hallazgos funcionales y de usabilidad del piloto se canalizan hacia el Product Backlog conforme al procedimiento de `VALIDACION_CON_USUARIOS.md`.
