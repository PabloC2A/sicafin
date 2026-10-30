# Plan de pruebas no funcionales — SICAFIN

**Versión:** 1.1
**Fuente:** RNF-01 a RNF-26 de `SICAFIN_Product_Backlog.xlsx`
**Regla:** los umbrales proceden de la fuente entregada. Cuando la arquitectura o la decisión aún es provisional, el resultado se registra como pendiente y no como incumplimiento automático.

## 1. Condiciones comunes

- Registrar commit, ejecutable, ambiente, Windows, CPU, RAM, disco, tamaño de base y configuración.
- Utilizar datos sintéticos reproducibles y una fecha operativa controlada.
- Realizar una corrida de calentamiento y al menos 30 repeticiones para operaciones interactivas.
- Reportar mínimo, mediana, p95, máximo, errores y bloqueos; un promedio aislado no basta.
- Comparar saldos, asientos y auditoría después de toda prueba de carga o fallo.
- No ejecutar pruebas destructivas sobre producción.

## 2. Matriz no funcional

| ID de prueba | RNF | Escenario y método | Datos/carga | Criterio de aprobación | Evidencia |
|---|---|---|---|---|---|
| PNF-PERF-01 | RNF-01 | Medir depósito, retiro y cobro desde confirmación hasta comprobante | Hardware Core i5, 8 GB, SSD; hasta 10 usuarios; ≥30 repeticiones por operación | Cada ciclo ≤3 s según la formulación del RNF; 0 pérdidas, duplicados o descuadres | medición por operación, p95, logs y conciliación |
| PNF-PERF-02 | RNF-02 | Ejecutar cierre diario completo con estación disponible | 5.000 socios activos; cartera y cheques representativos | ≤5 min; interfaz no bloqueada; resultado completo y conciliado | cronometraje, uso de recursos e informe de cierre |
| PNF-PERF-03 | RNF-03 | Ejecutar depósitos, retiros y cierres concurrentes | 10 usuarios simultáneos; 30 min; misma base/configuración candidata | 0 errores de base bloqueada, 0 pérdidas; espera de bloqueo ≤500 ms; asientos balanceados | guion de carga, p95 de bloqueo, errores y conciliación |
| PNF-SEG-01 | RNF-04 | Inspeccionar almacenamiento y verificar autenticación | usuarios sintéticos; base y logs de QA | no existe texto plano ni cifrado reversible; algoritmo aprobado con sal; contraseña original irrecuperable | configuración, inspección sanitizada y prueba negativa |
| PNF-SEG-02 | RNF-05 | Mantener sesión inactiva y probar reuso | sesión con formularios abiertos | al cumplir 30 min se cierran formularios/sesión y se exige reautenticación; no se confirma una operación pendiente | video/capturas temporizadas y auditoría |
| PNF-SEG-03 | RNF-06 | Ejecutar matriz rol–permiso en UI y servicio | roles de la matriz y muestra de permisos críticos | toda operación no autorizada se rechaza sin efecto persistido; concesión/castigo requieren permiso definido | matriz ejecutada, respuestas y comparación antes/después |
| PNF-AUD-01 | RNF-07 | Crear, modificar y consultar eventos; intentar editar/borrar la bitácora | eventos de cada módulo crítico | actor, UTC, módulo, acción y cambios presentes; actualización/borrado rechazados; filtros correctos | consultas, cadena de huellas e intentos rechazados |
| PNF-SEG-04 | RNF-08 | Fallar autenticación cinco veces y probar desbloqueo | usuario activo no privilegiado | bloqueo en el quinto fallo; credenciales válidas siguen rechazadas; solo administrador autorizado desbloquea | auditoría de intentos y cambio de estado |
| PNF-SEG-05 | RNF-09 | Intentar leer base/copia sin clave y con clave errónea | base cerrada con PII sintética | información sensible ilegible sin clave; acceso solo con clave válida; secretos ausentes de logs | comandos/resultados sanitizados |
| PNF-DISP-01 | RNF-10 | Medir disponibilidad operativa y recuperación | ventana 08:00–18:00, días hábiles; registro mensual | Disponibilidad = (minutos operativos programados − minutos de caída) / minutos operativos programados × 100; objetivo ≥99,5 %; mantenimiento avisado ≥24 h. La equivalencia de 2,6 h de la fuente requiere reconciliación | bitácora de disponibilidad, calendario y decisión sobre el conflicto |
| PNF-REC-01 | RNF-11 | Inyectar fallo en cada límite transaccional crítico | apertura, depósito, retiro, pago y cierre | rollback completo; estado final igual al inicial salvo auditoría expresamente permitida | snapshots/conteos antes/después y logs |
| PNF-REC-02 | RNF-12 | Ejecutar cierres diario, mensual y anual | base QA con ruta de respaldo separada | respaldo previo con fecha, hora y tipo; archivo abre/restaura; ruta distinta de base activa | archivos, hash, restauración e `integrity_check` |
| PNF-REC-03 | RNF-13 | Introducir un registro inválido dentro de un lote | conjunto con éxitos y fallos conocidos | comportamiento coincide con contrato aprobado: error individual trazado, restantes procesados e informe exacto; si atomicidad exige abortar, registrar conflicto de requisito | informe y conteos esperados/reales |
| PNF-USA-01 | RNF-14 | Revisar errores, validaciones y confirmaciones | muestra de todos los módulos P0/P1 | español ecuatoriano, problema y acción sugerida; sin trazas técnicas ni datos sensibles | checklist lingüístico y capturas |
| PNF-USA-02 | RNF-15 | Iniciar cada operación irreversible/alta | cierre de cuenta, castigo, reverso, cierres | confirmación explícita describe efecto; cancelar no produce cambios | capturas y comparación persistida |
| PNF-INT-01 | RNF-16 | Publicar asiento válido y descuadrado | importes con centavos y límites de redondeo | válido: débitos = créditos exactamente; inválido: operación abortada con detalle; ningún efecto parcial | asiento, sumas y error |
| PNF-INT-02 | RNF-17 | Conciliar ahorro/crédito contra mayor | conjunto cerrado con movimientos, reversos e intereses | diferencias = 0 para conjunto válido; una diferencia inyectada se identifica con detalle | informe y consulta fuente independiente |
| PNF-ARQ-01 | RNF-18 | Ejecutar fitness functions y revisar dependencias | solución completa | Dominio no referencia capas externas; dependencias siguen dirección aprobada | resultado NetArchTest y diagrama vigente |
| PNF-TEST-01 | RNF-19 | Generar cobertura sobre suite completa | configuración de cobertura oficial | Dominio y Aplicación ≥80 %; invariantes financieras identificadas al 100 %; todas las pruebas pasan | reporte de cobertura y lista de invariantes |
| PNF-REG-01 | RNF-20 | Probar límites Art. 316 debajo, en 90 %, en límite y sobre límite | activos, ahorro, crédito, activo fijo y oficina | alerta al 90 %; valor permitido hasta límite según contrato; exceso rechazado sin efecto | tabla de valores límite y auditoría |
| PNF-REG-02 | RNF-21 | Probar umbrales PLA y fraccionamiento | 4.999,99; 5.000; 9.999,99; 10.000 y operaciones fraccionadas | licitud/alerta/reporte según parámetros vigentes; conservación trazable | formularios, alertas y estructura generada |
| PNF-REG-03 | RNF-22 | Generar estructura SEPS con balance válido e inválido | corte conocido y catálogo versionado | archivo solo se habilita si cuadra; mapeo y versión identificables; descuadre bloqueado | archivo, validación y conciliación |
| PNF-REG-04 | RNF-23 | Cambiar escala/tasa mediante datos, no código | dos versiones de política aprobadas | cálculo usa versión vigente y conserva histórico; ningún cambio de binario | políticas, resultados y auditoría |
| PNF-REG-05 | RNF-24 | No ejecutar dentro del MVP | ATS excluido | marcado No aplica con aprobación de alcance; no afirmar cumplimiento SRI | acta de alcance |
| PNF-RET-01 | RNF-25 | Revisar políticas, archivo y recuperación histórica | registros contables y PLA sintéticos | política documenta ≥10 años físico y ≥15 digital; evidencia recuperable según muestra; borrado anticipado impedido | configuración, procedimiento y prueba de recuperación |
| PNF-AUD-02 | RNF-26 | Intentar editar/borrar asientos y ejecutar corrección | asiento publicado y usuario privilegiado | edición/borrado rechazados; ajuste/reverso nuevo, balanceado, vinculado y auditado | intentos, original y asiento correctivo |

## 3. Pruebas Avalonia/Windows

Aunque la entrega candidata propone WPF, la implementación actual usa Avalonia. Para la versión actual se agrega:

- ejecución headless de bindings, comandos, foco y navegación;
- ejecución nativa en las versiones de Windows aprobadas;
- escalas 100 %, 125 %, 150 % y 200 %;
- tema claro/oscuro;
- recorrido completo con teclado y Narrador;
- captura de frame o evidencia visual para regresiones críticas;
- diagnóstico de FPS, layout y render solo cuando exista un síntoma reproducible.

La matriz definitiva de Windows/CPU/DPI debe aprobarse antes de la certificación.

## 4. Conflictos que requieren decisión

| Conflicto | Tratamiento QA |
|---|---|
| 5 usuarios iniciales frente a RNF-03 de 10 | medir 5 como arquitectura inicial y 10 como requisito; no declarar RNF-03 cumplido con solo 5 |
| Argon2id propuesto frente a PBKDF2 implementado | probar la implementación real y registrar la desviación; Product Owner/seguridad decide la convergencia |
| Batch tolerante a fallos frente a atomicidad | definir por proceso si el límite transaccional es por registro o por lote antes de fijar el oráculo |
| WPF/gRPC propuesto frente a Avalonia/local actual | ejecutar la matriz aplicable a la versión; mantener la topología propuesta como prueba condicionada |
| Reglas SEPS provisionales | usar datos versionados y marcar resultado pendiente de aceptación normativa |
| RNF-10: 99,5 % frente a 2,6 h/mes | Para 22 días de 10 h, 0,5 % equivale a 1,1 h, no a 2,6 h. Conservar ambos datos de la fuente, calcular con el calendario real y resolver la contradicción antes de aceptar el RNF |

## 4.1 Estado de los valores normativos

Las filas REG y RET reproducen requisitos de la entrega candidata, no constituyen una certificación de normativa vigente. El responsable funcional debe identificar norma, versión, aplicabilidad y decisión antes de ejecutar su aceptación. Las reglas provisionales N-02, N-05 y N-06 del registro de diseño mantienen su condición. QA no resolverá discrepancias normativas eligiendo un valor por conveniencia.

## 5. Salida no funcional

La versión no supera la puerta si falla un RNF de prioridad Alta aplicable, si falta evidencia de recuperación o si existe pérdida, duplicación, descuadre o acceso no autorizado. Los RNF fuera del MVP o condicionados por una decisión deben aparecer como `No aplica aprobado` o `Bloqueado por decisión`, nunca como aprobados por omisión.
