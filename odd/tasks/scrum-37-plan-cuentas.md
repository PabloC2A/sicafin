# SCRUM-37 · Plan de cuentas y matriz contable

Objetivo: implementar contrato gRPC, backend y QA de CU-D8.8. Rama: `codex/scrum-37-plan-cuentas` desde `d2a939a`.
Entrega: `ask-on-risk`. Previsión preliminar: más de 400 líneas, ajustable tras la exploración. Pruebas: .NET 10 y Microsoft.Testing.Platform.

## Specs

- S1. «excelente realiza la implementacion de scrum-37». Aplicar la ficha `SCRUM-37_cu-d8-8-mantener-plan-de-cuentas-y-matriz-contab.md` y sus CA-1 a CA-8 en el alcance de contrato, backend y QA.
- S2. «con su propia rama y worktree sin solaparse entre agentes». Trabajar en la rama aislada, con la implementación de pantallas reservada a Denis según el alcance previo.
- S3. «tu si realiza la parte de qa porfavor solo escritorio o ui o frontend no hagas me refiero a codigo de pantallas y asi.» Ejecutar las pruebas de backend y aceptación, sin cambios en la aplicación de escritorio.

## Tasks

- [x] T1 · S1–S3 · exploración delegada, completada · Verificar plantilla de importación, reglas y evidencias de CA-2, CA-4 y CA-5, y superficie de archivos.
- [x] T2a · S1–S3 · inline, pruebas de dominio aprobadas · Reglas de cuentas de movimiento y pruebas de dominio (CA-3 y CA-4).
- [x] T2b · S1–S3 · implementación y QA local verificados · Contrato y caso de uso completo; resolver formato de CA-2 y vínculo de evidencia de CA-5 antes de congelar el contrato.
- [ ] T3 · S1–S3 · revisión nativa escalada · Compuerta, pruebas de arquitectura, validación de mensajes con SCRUM-81 y revisión independiente según riesgo.

## Log

- L1 · 2026-11-27 · «excelente realiza la implementacion de scrum-37»
- El worktree activo tiene cambios de SCRUM-32. SCRUM-37 usa un worktree separado en `C:/Users/Pablo/Desktop/dev_sicafin/SICAFIN-worktrees/scrum-37`; el índice CodeGraph está inicializado.
- U-01, SCRUM-82 y U-02 están integrados en el master local. El CA-6 requiere el catálogo de SCRUM-81; el commit local `7139124` aún no está integrado.
- El modelo `gpt-6.1-luna` exigido para el explorador no está disponible en el entorno. No se aplicaron cambios de código.
- L2 · 2026-11-27 · «si». Autorización de gpt-6-luna para la exploración.
- Mapeo completado. No se encontró el formato oficial de importación, ni una columna o vínculo de aprobación en con_plan_cuenta. La línea base pasa 63 pruebas de arquitectura. Se inicia la porción de dominio que no depende de ambas decisiones.
- T2a. RED observado como CS0234 antes de introducir CuentaContable. GREEN: 13 casos de validación de cuentas de movimiento. El cambio aún no está integrado a una operación D8.
- Propuesta para decidir: plantilla CSV UTF-8 y trazabilidad del acta y fecha de aprobación mediante una resolución del órgano directivo registrada en el resultado del comando, aprovechando aud_comando_procesado dentro de la misma transacción.
- Engram rechazó el guardado del espejo en esta sesión por falta de registro del host.
- L3 · 2026-11-27 · «si». Se aprueba CSV UTF-8 y vincular la resolución, el acta y la fecha en el registro inmutable del comando, sin cambios de esquema.
- El contrato D8 admite mantenimiento de cuentas, reglas y conceptos y carga CSV. El puerto de lectura del CSV pertenece a D8; IImportadorApertura de SCRUM-141 conserva el contrato de saldos de apertura.
- La compuerta reveló una referencia directa del servicio a Dominio. Se corrigió mediante tipos de Aplicación y Arquitectura volvió a pasar 63 pruebas.
- Prueba aislada con el commit 7139124 de SCRUM-81: 90 casos aprobados (27 de SCRUM-37 y 63 de arquitectura). Se comprobó el mensaje exacto del catálogo para un rechazo real E-CON-010. No se incorporó el commit de SCRUM-81 a la rama.
- Riesgo: ítems 2 y 4. La operación controla el rol Contador y decide el alcance de una transacción de importación y trazabilidad concurrente.
- Revisión independiente y corrección. RED de CA-2: solo fila 3 en los rechazos; GREEN: filas 3 y 4 y reversión completa. El repositorio abre un punto de guardado por fila y revierte el lote si acumula errores. El rechazo de cuentas con subcuentas también se verifica en el servicio.
- Clasificación de CA-6. Los rechazos de cuenta prohibida y jerarquía se provocan en SQLite (E-CON-010/011). E-CON-012 se verifica desde el servicio y el disparador de inserción de padre con movimiento es inalcanzable conforme a la ficha. Los rechazos de borrado y mutación de campos versionados (E-DAT-001/003) y de doble cierre (E-DAT-004) se provocan en una copia del catálogo. Los comandos D8 conservan las filas históricas: nunca borran, cierran solo filas abiertas bajo la transacción inmediata y agregan nuevas reglas de matriz por vigencia, sin UPDATE de contexto (E-CON-022). La combinación de contexto E-CON-021 se rechaza en dominio; los solapes de nómina se evitan al exigir vigencia posterior y cerrar el periodo anterior (E-DAT-006 permanece como respaldo SQLite). Los disparadores de bitácora registran los cambios aceptados, no exponen errores individuales por cada tabla, y la prueba de carga comprueba que v_aud_cadena_rota queda vacía.
- Verificación final combinada con SCRUM-81, sin integrarlo en esta rama: 102 comprobaciones aprobadas, con igualdad de mensaje del catálogo para E-CON-010 y E-CON-011.
- Verificación final: build Release sin advertencias, formato conforme, 95 pruebas dirigidas (32 de SCRUM-37 y 63 de arquitectura), suite sin carga con 372 aprobadas y una omisión prevista. SQLite 28/28 y paridad de la entrega correctas.
- La revisión independiente confirmó por inspección la corrección de CA-2 y CA-3. No obtuvo ejecución propia por límites del entorno de verificación. La clasificación de los disparadores complementa la evidencia de CA-6.
- El commit funcional contiene el contrato, backend, QA y este registro. La revisión nativa y la integración con SCRUM-81 en master se registran como pendientes.
- Revisión nativa sobre `8d444c0`. Corrección acotada de CA-2 y CA-5. El CSV informa errores de formato y SQLite en la misma respuesta y revierte el lote. La resolución DIRECTIVO solo acredita las cuentas activas cuyo alcance coincide con la huella `PLAN_CUENTAS_SHA256`, documentada en el contrato D8. RED reproducido en ambas regresiones antes de implementar la corrección.
- Revisión nativa de 8d444c0. El commit correctivo 13b7db3 consume la ronda acotada. El validador verificó todos los hallazgos originales, pero escaló TV-001: con CSV prevalidado, una fila rechazada por SQLite toma precedencia sobre E-CON-ACTA para cuentas activas sin resolución aplicable. Falta una decisión de mantenimiento antes de otro candidato.
- Verificación de 13b7db3: 95 pruebas dirigidas, suite sin carga con 372 aprobadas y una omisión prevista, y 102 comprobaciones en copia aislada con SCRUM-81. Sin publicación.
- L4 · 2026-11-27 · «**sí**, que priorice `E-CON-ACTA` cuando falta resolución válida antes de evaluar filas en SQLite». Se abre un candidato separado desde 13b7db3 para TV-001.
- RED reproducido con resolución ausente y ajena. GREEN: se valida la resolución antes del primer punto de guardado; las dos regresiones verifican E-CON-ACTA y ausencia de filas y comando persistidos. El lote autorizado conserva todos los diagnósticos mixtos y revierte por completo. Compilar Release y formato correctos; 97 pruebas dirigidas y de arquitectura aprobadas.
- Revisión independiente del nuevo delta: TV-001 corregido por inspección, sin bloqueantes. La ejecución de las pruebas quedó a cargo del agente principal.
- Suite sin carga del nuevo candidato: 374 aprobadas, una omisión prevista y cero fallos. El cambio queda en un commit funcional separado; la transacción nativa anterior permanece escalada.
