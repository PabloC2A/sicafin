# SICAFIN · Validación con usuarios

Estado: APROBADO, aprobado por Pablo Criollo (Product Owner) el 19/11/2026
Fecha: 19/11/2026 · Fases: Discover, Verify

## 1. Propósito

Las **100 especificaciones de la versión 1** (los `100` elementos registrados en Jira, incluidas `SCRUM-154`, `SCRUM-155` y `SCRUM-156`) ya están aprobadas por el Product Owner (`DEC-16`, `DEC-80`, `DEC-81`) con fundamento normativo, en SAC2020 y en los manuales tipo de la SEPS. La validación con usuarios reales confirma en terreno, antes y durante la construcción incremental, tres dimensiones operativas:

1. que el flujo implementado coincide con la secuencia operativa real de cada rol en la caja;
2. que la interfaz deja inequívoco qué valida el sistema y qué decide la persona responsable;
3. que cada rol completa sus tareas ordinarias sin asistencia técnica permanente.

## 2. Participantes

| Rol | Cantidad | Origen | Prioridad |
|---|---|---|---|
| Cajero | 2–3 | Caja piloto y caja de referencia | Alta (flujo vertical) |
| Contador / auxiliar contable | 2 | Caja piloto y contador externo del sector | Alta |
| Oficial de cumplimiento | 1–2 | Caja piloto | Alta |
| Analista financiero (oficial de crédito) | 1–2 | Caja piloto | Media |
| Tesorero | 1 | Caja piloto | Media |
| Representante legal / gerente | 1–2 | Caja piloto | Media |
| Secretario | 1 | Caja piloto | Media |
| Auditor (órgano de control) | 1 | Caja piloto | Baja |
| Administrador del sistema | 1 | Caja piloto | Baja |

Siempre que sea factible participan representantes de una caja de ahorro y de una caja comunal. Cada participante firma consentimiento informado breve: no se graba audio ni pantalla sin autorización expresa y las pruebas operan exclusivamente con datos ficticios o anonimizados.

## 3. Calendario de validación

Conforme a `DEC-78`, el desarrollo no espera recorridos previos con maquetas estáticas para aprobar especificaciones: las pantallas se construyen directamente sobre los requisitos aprobados y se validan sobre incrementos ejecutables reales.

| Momento | Actividad | Insumo resultante |
|---|---|---|
| Antes del Sprint 1 (en paralelo a arranque) | Entrevistas de contexto con cajero, contador y oficial de cumplimiento | Calibración operativa del corte vertical y línea base (`METRICAS.md`) |
| Sprints 6, 7, 12, 13 y 14 (revisión de hitos internos) | Prueba de usabilidad sobre las pantallas reales del incremento ejecutado | Ajustes de interfaz o criterios canalizados al Product Backlog |
| Sprint 15 y semanas 3–10 de estabilización (piloto) | Observación directa en operación paralela y encuesta breve por fase | Criterios de salida del piloto (`PLAN_DE_PILOTO.md`) e insumos para V2 |

## 4. Guiones de entrevista (30–45 minutos)

Preguntas transversales a todos los roles:

1. Describa su jornada habitual de trabajo, desde la apertura hasta el cierre.
2. Qué tarea consume mayor tiempo o conlleva mayor riesgo operativo si se comete un error.
3. Qué operaciones aprueba o firma directamente y cuáles requieren segunda persona u órgano directivo.
4. Ante un descuadre al cierre del día o del mes, cómo identifica su origen y cómo lo corrige.
5. Qué requerimientos de la SEPS, la UAFE o el órgano de control generan mayor fricción en su preparación actual.

| Rol | Preguntas específicas |
|---|---|
| Cajero | Cómo abre y cierra turno, cómo verifica el efectivo esperado, qué solicita ante montos altos en efectivo, quién testifica el arqueo y cómo corrige un error |
| Tesorero | Cómo autoriza y registra entregas entre caja y bóveda, pagos propios a proveedores y colocaciones en entidades financieras |
| Contador / auxiliar | Duración y secuencia del cierre mensual, asientos manuales frecuentes, conciliación de auxiliares contra mayor y envío de estructuras |
| Oficial de cumplimiento | Cómo detecta operaciones inusuales, qué evidencia revisa, cómo arma el RESU mensual y qué datos del socio suelen faltar |
| Analista financiero | Documentación exigida en solicitudes, cálculo de capacidad de pago, resolución en comité y seguimiento de mora |
| Representante legal / gerente | Decisiones mensuales recurrentes, indicadores críticos y mecanismo actual de aprobación de tasas y topes |
| Secretario | Verificación del vínculo común en la admisión del socio y registro de sesiones y resoluciones |
| Auditor (órgano de control) | Evidencia que inspecciona periódicamente, revisión de excepciones de control dual y brechas actuales de trazabilidad |
| Administrador del sistema | Gestión de accesos y roles incompatibles, periodicidad de respaldos cifrados y última prueba de restauración |

## 5. Pruebas de usabilidad sobre pantallas construidas (45–60 minutos)

**Método.** Sesión individual por rol ejecutando tareas reales sobre la aplicación de escritorio conectada al equipo principal con datos de prueba, bajo técnica de pensamiento en voz alta. Facilita Denis Ruiz (QA/Frontend) y observa Pablo Criollo (Product Owner) o registro de síntesis asistida, sin intervenir salvo bloqueo total.

**Registro por tarea:** completada sin ayuda / con ayuda / no completada; tiempo de ejecución; errores observables; comentarios y pregunta de control de atribución («¿quién autorizó o decidió esta operación: usted o el sistema?»).

| Rol | Tareas de la prueba | Criterio de éxito esperado |
|---|---|---|
| Cajero | Abrir turno; depositar a un socio; retirar; intentar depósito sobre tope normativo; registrar formulario de licitud; cerrar turno con arqueo guiado | Completa sin ayuda y explica con claridad el motivo del rechazo por tope |
| Tesorero | Registrar traslado de efectivo entre caja y bóveda; registrar orden de pago con soporte y orden de ingreso; consultar cuentas bancarias e inversiones permitidas | Completa el flujo sin asistencia; distingue la autorización humana del registro contable |
| Contador | Inspeccionar el asiento automático de un depósito; registrar y enviar a aprobación un asiento manual; cuadrar auxiliares; ejecutar cierre de período | Completa sin ayuda e identifica la diferencia de prueba sembrada |
| Analista financiero | Registrar solicitud de crédito; completar expediente; revisar capacidad de pago calculada; preparar expediente para comité | Completa el flujo reconociendo que la recomendación crediticia es suya |
| Oficial de cumplimiento | Abrir bandeja de alertas; analizar evidencia y cerrar alerta con decisión motivada; revisar y exportar borrador de RESU | Registra análisis y decisión sin atribuir juicio automático al sistema |
| Representante legal | Aprobar parámetro normativo con su fuente; revisar excepciones de segunda persona; registrar firma sobre estado financiero | Identifica con precisión qué aprueba y con qué respaldo normativo |
| Secretario | Registrar persona, admitir socio verificando vínculo común, abrir cuenta de ahorro | Completa el alta integral sin asistencia |
| Auditor (órgano de control) | Verificar integridad de bitácora y sello diario; consultar excepciones a controles de segunda persona; revisar documentos de soporte de una operación | Valida trazabilidad e integridad de bitácora sin posibilidad de alterar datos |
| Administrador del sistema | Intentar asignar dos roles incompatibles a un usuario; ejecutar respaldo cifrado en LAN y verificar prueba de restauración | Advierte la alerta de incompatibilidad y completa el respaldo verificado |

**Escala breve de cierre (1 a 5):** facilidad de uso, claridad de mensajes de validación, confianza en los cálculos y claridad sobre quién decide.

## 6. De hallazgo a cambio en el Product Backlog

Ningún hallazgo modifica directamente el código ni el backlog sin decisión del Product Owner:

```text
Hallazgo → Ficha → Clasificación → Delta en CAMBIOS_PARA_JIRA.md (Planificador) → Decisión del Product Owner → Jira
```

1. **Ficha del hallazgo:** registra rol, tarea, comportamiento observado, cita textual, frecuencia, severidad (bloquea / dificulta / molesta) y unidad o caso de uso afectado.
2. **Síntesis por hito:** consolida hallazgos agrupados por frecuencia e impacto operativo.
3. **Clasificación:**

| Tipo | Ejemplo | Destino |
|---|---|---|
| Defecto funcional | El comprobante omite el aviso de no cobertura del seguro de depósitos | Defecto enlazado a la unidad de origen |
| Ajuste de interfaz o usabilidad | Reordenar campos en pantalla sin alterar reglas de negocio | Ajuste en la unidad o mejora priorizada por el Product Owner |
| Ajuste de criterio de aceptación | Incluir desglose adicional en arqueo por denominación | Cambio formal de criterio (requiere nueva revisión antes de construir) |
| Necesidad nueva fuera de V1 | Recordatorios automáticos a socios | Elemento candidato para V2 |
| Política interna de la caja | Monto límite para doble firma en retiros | Parámetro versionado aprobado por la caja |

4. **Propuesta y aplicación en Jira (`DEC-04`):** El rol de Producto documenta la propuesta aprobada por el Product Owner, quien la aplica directamente en Jira (`proyecto SCRUM`) como fuente única y actualiza [`02_planificacion/CAMBIOS_PARA_JIRA.md`](../02_planificacion/CAMBIOS_PARA_JIRA.md) sin contradecir decisiones firmadas (`DEC-42` a `DEC-86`).
5. **Decisión:** el Product Owner aprueba, ajusta, pospone o descarta cada cambio y es el único autorizado a aplicarlo en Jira.
6. **Retorno al usuario:** en la siguiente sesión con la caja piloto se informa la resolución adoptada sobre sus observaciones.

## 7. Entregables de cada ronda de validación

| Entregable | Contenido |
|---|---|
| Fichas de hallazgos | Registro estructurado por observación en prueba o entrevista |
| Síntesis de usabilidad | Tasas de éxito por rol y tarea, tiempos, métricas de escala breve y prioridades |
| Deltas para Jira (si aplican) | Propuestas redactadas por el Planificador en `02_planificacion/CAMBIOS_PARA_JIRA.md` para decisión del Product Owner |
