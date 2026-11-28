# Plan Maestro de Pruebas QA — SICAFIN

**Código:** PMP-QA-SICAFIN-001
**Versión:** 3.3 — delta operativo sobre 3.2
**Estado:** Propuesta para revisión técnica y funcional; no es informe de ejecución
**Fecha:** 27 de noviembre de 2026
**Sistema:** SICAFIN — Sistema Contable Financiero para Cajas de Ahorro
**Línea base:** master `0ef967a30c65a97f16818a6660ece4972b2ae06b`, PR #18 integrado
**Propietario:** responsable QA por designar; aprobación técnica, funcional y de seguridad pendientes. Uso interno; no incluir datos personales ni secretos.

## Control del cambio y continuidad

| Versión | Cambio | Motivo y alcance |
|---|---|---|
| 3.2, 23-11-2026 | Plan Maestro y anexos de cartera completa | Inventario de producto y planificación anterior. Antecedente conservado en el historial del proyecto. [Paquete QA anterior](https://github.com/PabloC2A/sicafin/tree/e694cb5e/docs/06-plan-de-pruebas) |
| 3.3, 27-11-2026 | Sustituye la campaña operativa de arquitectura EF Core/REST por la línea base gRPC; retraza acceso y núcleo; separa hitos pendientes | Adecuar la ejecución al producto presente. Este documento es autónomo para la campaña 3.3. |

El plan 3.2 conserva como **anexo de alcance futuro** sus objetivos, inventario de 28 RF y 96 casos de uso, decisiones y fichas financieras, de reportes, recuperación y homologación. Su catálogo y anexos no se copian ni se consideran aprobados para esta arquitectura. CP-SEG-001/002 y CP-UI-001 se reexpresan abajo; sus supuestos de tecnología y bloqueo se sustituyen por el contrato y configuración de esta versión. Las fichas de REST/EF y de procesos aún ausentes quedan **diferidas**, no ejecutadas ni aprobadas. Antes de activar cualquier capacidad futura se conciliará su ficha 3.2 con criterios y contrato nuevos, datos, permisos y oráculo financiero aprobados. Los anexos históricos se consultan desde el enlace al paquete anterior.

## Propósito y objetivos

Definir evidencia reproducible para decidir la calidad de SICAFIN: cumplimiento funcional, integridad y atomicidad financiera, autenticación y autorización, auditoría y protección de datos, recorridos reales, accesibilidad, compatibilidad, recuperación y rendimiento. Los objetivos de contabilidad y procesos financieros se mantienen para campañas futuras; este delta no afirma que estén disponibles ni validados. La aceptación de una entrega solo cubre su alcance y SHA declarados.

## Alcance y arquitectura de la campaña

Perfil actual: Avalonia Desktop en Windows x64; .NET SDK según [global.json](../../../global.json), versión 10.0.404 con `latestPatch`; servicio `SICAFIN.Servicio` por gRPC/TLS; Dapper y SQLite3 Multiple Ciphers; clientes dependientes de `SICAFIN.Contratos`, no de implementación de servidor. El contrato común incluye `ConsultarEstadoComando`; D13 expone `IniciarSesion`: [común](../../../src/SICAFIN.Contratos/Comun/comun.proto), [D13](../../../src/SICAFIN.Contratos/D13/SeguridadYAdministracion.proto). No existe RPC de cierre voluntario ni de desbloqueo en este contrato. El desbloqueo se verifica en aplicación donde está implementado; no se declara recorrido remoto o UI inexistente.

Incluidos en línea base: SCRUM-31 acceso, roles/permisos, rechazo y bloqueo configurable, inactividad y reautenticación, autorización de desbloqueo en aplicación, auditoría y protección de credenciales; U-01 persistencia transaccional, idempotencia, consulta de comando, aislamiento y transporte. El diagnóstico y navegación existentes se prueban donde la pantalla y los contratos lo permiten. En la campaña base no se ejecutan casos de módulos de negocio ausentes, ni pruebas REST, EF Core o cierre voluntario. Linux/macOS requieren homologación posterior. La ausencia de interfaz de una operación se registra como límite de cobertura, no como prueba aprobada.

## Hitos, fuentes y matriz de cobertura

Cada hito se ejecuta sobre su SHA: ramas o PR no integrados no cambian el resultado de la línea base. Las fichas aprobadas y contratos del SHA candidato prevalecen para ampliar casos; ante contradicción se registra bloqueo y se pide decisión, sin inventar comportamiento.

| Hito | Estado para este plan | Cobertura y nivel | Casos |
|---|---|---|---|
| [SCRUM-31](https://utpl-team-i5tlvmcv.atlassian.net/browse/SCRUM-31), PR #18 | Integrado en baseline | Acceso, errores, rol y sesión: UI headless/nativa + integración gRPC/SQLite + aplicación | A01–A07 |
| U-01, núcleo común | En baseline | Transacción, idempotencia, resultado incierto, aislamiento y TLS: integración/contrato | N01–N04 |
| [SCRUM-32](https://utpl-team-i5tlvmcv.atlassian.net/browse/SCRUM-32), PR #17 | Pendiente de revisión/integración; issue #20 como referencia histórica opcional | Usuarios, roles y suplencias. Preparar casos sobre el contrato del candidato y la ficha de Jira | Gate H32 |
| [SCRUM-40](https://utpl-team-i5tlvmcv.atlassian.net/browse/SCRUM-40), PR #15 | Pendiente de revisión/integración; issue #19 como referencia histórica opcional | Registro y revocación del consentimiento. Verificar permisos, respaldo e historial | Gate H40 |
| [SCRUM-81](https://utpl-team-i5tlvmcv.atlassian.net/browse/SCRUM-81), PR #21 | Pendiente de revisión/integración | Catálogo de errores: solo sobre candidato que lo contenga; disparadores, traducción y mensaje/acción | E01 |

Las trazas técnicas de acceso son [pruebas SCRUM-31](../../../tests/SICAFIN.Pruebas/D13/ServicioIniciarSesionPruebas.cs), [modelo de acceso](../../../src/SICAFIN.Escritorio/Pantallas/PantallaAdministracionViewModel.cs) y [validador](../../../src/SICAFIN.Servicio/Sesion/ValidadorSesion.cs). Las de núcleo son [unidad de trabajo](../../../tests/SICAFIN.Pruebas/Nucleo/UnidadDeTrabajoPruebas.cs), [servidor](../../../tests/SICAFIN.Pruebas/Nucleo/ServidorGrpcPruebas.cs) y [canal](../../../tests/SICAFIN.Pruebas/Nucleo/CanalServicioPruebas.cs). Las referencias a pruebas son localizadores de evidencia potencial, no resultados de ejecución.

## Estrategia, riesgo y datos

Prioridad P0: probabilidad e impacto altos en seguridad, aislamiento, pérdida o duplicación de datos; cubrir transiciones, rechazos y límites de configuración. P1: probabilidad o impacto relevante en interacción y diagnóstico; cubrir camino principal y fallo representativo. P2: compatibilidad futura y funciones aún no incorporadas; se planifica al entrar en alcance. No se ensaya el producto cartesiano de roles, transportes y estados: se seleccionan clases equivalentes y transiciones relevantes.

Usar pruebas de dominio/aplicación para reglas y errores exactos, integración con servicio real gRPC/TLS y SQLite3MC para frontera y persistencia, headless para enlace de controles y navegación, y sesión Windows nativa para teclado y presentación. UAT requiere responsable funcional y oráculos de negocio; no sustituye integración. Cada prueba de integración usa copia temporal de la base inicial, funciones SQL de prueba y certificados de prueba; nunca modificar la base distribuida. Preparar usuarios sintéticos activo, inactivo/bloqueado, autorizado y no autorizado, roles con permisos distintos y comandos con UUID conocidos; reiniciar copia y reloj controlado entre casos. No usar datos personales de producción, tokens reales ni secretos en registros o evidencias.

## Catálogo ejecutable de regresión

Salvo indicación, los casos requieren el SHA identificado, base temporal con datos sintéticos, servicio de prueba y sesión o permisos indicados. Registrar configuración efectiva, resultado y evidencia sanitizada. No suponer que un método existente haya pasado.

### A01 — Ingreso y menú por permisos (P0)

**Traza:** SCRUM-31/CA-1 y CA-3; CP-SEG-001 de 3.2 adaptado. **Preparación:** usuario activo con clave conocida y un permiso para una pantalla de prueba; otra pantalla exige permiso no concedido. **Pasos:** 1. Abrir la pantalla real. 2. Introducir usuario y clave. 3. Activar Iniciar sesión. 4. Consultar sesión y menú. **Resultado:** autenticación exitosa, menú incluye pantalla autorizada y excluye restringida; contraseña y usuario se limpian tras éxito. Comprobar también que el token no aparece en evidencia ni logs. Nivel: UI headless más gRPC/TLS real.

### A02 — Rechazo y segundo intento (P0)

**Traza:** SCRUM-31/CA-2; CP-SEG-002 adaptado. **Preparación:** usuario activo con límite configurable mayor que un fallo. **Pasos:** 1. Introducir clave incorrecta. 2. Enviar. 3. Comprobar pantalla, usuario, error y clave. 4. Introducir la clave correcta. 5. Enviar. **Resultado:** primer intento rechazado con mensaje público uniforme de credenciales, sin sesión y con contraseña vacía; usuario permanece para corregir; segundo intento autentica y borra el error. En aplicación verificar código `E-SEG-CREDENCIALES`; no exigir que el mensaje público revele estado de cuenta. Nivel UI e integración.

### A03 — Límite y bloqueo (P0)

**Traza:** SCRUM-31/CA-2. **Preparación:** límite de fallos configurado en 3 y usuario activo sin intentos previos. **Pasos:** 1. Enviar dos claves incorrectas. 2. Enviar tercera incorrecta. 3. Enviar clave correcta. 4. Consultar estado y auditoría sintética. **Resultado:** primeros rechazos `E-SEG-CREDENCIALES` en aplicación; tercero `E-SEG-USUARIO-BLOQUEADO`; intento posterior sigue bloqueado. Respuesta pública de acceso permanece uniforme. Repetir con límite 2 en prueba de frontera; el valor 3 es dato de prueba, no política universal.

### A04 — Inactividad y reingreso (P0)

**Traza:** SCRUM-31/CA-3. **Preparación:** sesión válida, reloj controlado e inactividad configurada en 10 minutos. **Pasos:** 1. Avanzar 9 minutos y validar token. 2. Avanzar 10 minutos y un segundo desde la última actividad. 3. Validar token. 4. Propagar vencimiento al modelo de ventana. 5. Reautenticar con clave válida. **Resultado:** primera validación válida; segunda `E-SEG-SESION-VENCIDA`, fin de sesión persistido; ventana vuelve a acceso y retira menú protegido; reingreso exige credenciales y genera sesión nueva. El valor configurado es dato de prueba. Si reingreso UI no tiene prueba automatizada, registrar evidencia nativa o pendiente.

### A05 — Desbloqueo autorizado (P0)

**Traza:** SCRUM-31/CA-4. **Preparación:** usuario bloqueado, actor con permiso `d13.desbloquear_usuario` y actor sin él. **Pasos:** 1. Solicitar desbloqueo en aplicación como actor sin permiso. 2. Comprobar rechazo y estado bloqueado. 3. Solicitarlo como actor autorizado. 4. Ingresar con clave correcta. **Resultado:** rechazo sin autorización; actor autorizado habilita ingreso posterior y queda evidencia de auditoría. Código esperado en aplicación: `E-SEG-PERMISO-DENEGADO`.

### A06 — Repetición y auditoría (P0)

**Traza:** SCRUM-31/CA-5/CA-6/CA-7. **Preparación:** usuario activo y comando UUID fijo, base temporal. **Pasos:** 1. Ejecutar ingreso. 2. Repetir con el mismo identificador. 3. Consultar sesiones y bitácora. 4. Intentar operación prohibida contra usuario técnico o sesión. **Resultado:** no se duplica sesión ni auditoría; no se expone token en base; disparadores rechazan modificación prohibida y se conserva integridad. Comparar cada código con el disparador real y la prueba del SHA.

### A07 — Teclado en Windows (P1)

**Traza:** CP-UI-001 y PNF-ACC-01 de 3.2, aplicados a acceso actual. **Preparación:** Windows x64, ventana nativa, usuario activo. **Pasos:** 1. Navegar por controles de acceso con Tab y Shift+Tab. 2. Introducir credenciales. 3. Activar envío mediante teclado. 4. Provocar y corregir error. **Resultado:** foco visible y orden lógico, campos y acción alcanzables, sin trampa; error comprensible; acceso y corrección completables con teclado. Registrar orden y entorno; revisión de lector y contraste según matriz no funcional.

### N01 — Atomicidad y rechazo (P0)

**Traza:** U-01/CA-4; [UnidadDeTrabajoPruebas](../../../tests/SICAFIN.Pruebas/Nucleo/UnidadDeTrabajoPruebas.cs). **Preparación:** copia aislada y sesión válida. **Pasos:** 1. Abrir transacción y crear cambios sintéticos. 2. Provocar rechazo real de disparador. 3. Consultar filas tras rollback. **Resultado:** cambios parciales ausentes; error funcional con código del disparador y mensaje sin SQL crudo; registro de rechazo según contrato. Confirmar escritor único y reversión al disponer sin confirmar en pruebas separadas existentes.

### N02 — Idempotencia y conflicto (P0)

**Traza:** U-01/CA-5. **Preparación:** comando y actor sintéticos con UUID fijo. **Pasos:** 1. Confirmar comando. 2. Repetir el mismo comando como mismo usuario. 3. Repetir identificador como otro usuario. 4. Contar filas y bitácora. **Resultado:** repetición del propietario devuelve resultado original sin duplicar; otro usuario recibe `E-COM-IDEMPOTENCIA-CONFLICTO`; persiste una sola operación. La concurrencia se verifica con la prueba específica de reintentos concurrentes.

### N03 — Estado de comando y aislamiento (P0)

**Traza:** U-01/CA-13; contrato `ServicioComun.ConsultarEstadoComando`. **Preparación:** comando confirmado del usuario A, sesión A y sesión B, y UUID inexistente. **Pasos:** 1. Consultar como A. 2. Consultar el mismo ID como B. 3. Consultar ID inexistente como A. 4. Consultar ID mal formado como A. **Resultado:** A recibe `encontrado=true` y resultado correspondiente; B y consulta inexistente reciben `encontrado=false` sin datos; ID inválido recibe `E-COM-COMANDO-ID`. En incertidumbre de red, el cliente marca verificación pendiente y consulta antes de considerar confirmada la operación; no reenvía a ciegas.

### N04 — TLS y sesión (P0)

**Traza:** U-01/CA-7/CA-9/CA-11. **Preparación:** servidor real, CA y certificado sintéticos, pin correcto, variantes con SAN o pin incorrecto y dos sesiones. **Pasos:** 1. Conectar con configuración válida. 2. Consultar recurso protegido sin sesión. 3. Repetir con sesión válida. 4. Intentar conexión con SAN incorrecto. 5. Intentar conexión con pin incorrecto. **Resultado:** canal válido funciona; acceso protegido sin sesión se rechaza; sesión válida accede según autorización; ambas variantes TLS inválidas se rechazan sin enviar comando de escritura. No registrar certificados privados ni tokens.

### E01 — Catálogo de errores (P0, condicionado a SCRUM-81)

**Traza:** SCRUM-81/CA-1 a CA-3 y candidato PR #21. **Preparación:** SHA candidato con catálogo y copia temporal. **Pasos:** 1. Enumerar códigos de `RAISE` de negocio del esquema. 2. Comparar cada código con catálogo. 3. Provocar un disparador real y una restricción única. 4. Comparar mensaje y acción con la causa. 5. Revisar respuesta cliente. **Resultado:** cada disparador tiene código y entrada; se conservan código y clasificación, texto y acción útiles y coherentes; ninguna respuesta al usuario contiene SQL crudo o detalle sensible. Revisar especialmente vigencia ya cerrada `E-DAT-004`; el mensaje debe describir esa causa. Sin candidato integrado, resultado del hito es pendiente.

## No funcionales y compatibilidad

| Tipo | Verificación y objetivo | Estado/condición |
|---|---|---|
| Seguridad | Ejecutar A02–A06 y N02–N04; rechazos y aislamiento según oráculos; sin credenciales, token ni SQL crudo en respuesta o evidencia. | Aplicable por SHA. |
| Accesibilidad | A07 y revisión de nombres, roles, foco y contraste frente a WCAG 2.2 AA; contraste 4,5:1 texto normal y 3:1 texto grande/componentes aplicables, conforme PNF-ACC-01 3.2. | Windows nativo; registrar criterios y lector utilizados. |
| Compatibilidad | Windows x64: instalación/perfil y versiones concretas del manifiesto; 100 % de perfiles ofrecidos identificados deben superar humo y A07. | Linux/macOS diferidos hasta homologación y matriz aprobada. |
| Rendimiento/carga | Medir operaciones realmente disponibles en topología y carga aprobadas; conservar percentiles y evidencia. | Sin objetivos de latencia/caudal aprobados para esta arquitectura: decisión pendiente, no declarar aprobado. |
| Recuperación | Para respaldos/restauración disponibles, medir resultado y tiempos con copia sintética. | RPO/RTO pendientes de aprobación; no declarar cumplimiento sin ellos. |
| Localización | Comprobar español ecuatoriano y legibilidad de mensajes incluidos; datos/formatos financieros solo con criterios aprobados. | Sin matriz de idiomas adicional; no inventar locales soportados. |

## Entradas, puertas y salida

**Entrada:** candidato identificado por SHA, compilación reproducible con SDK de `global.json`, alcance y criterios identificados, configuración y fixtures sintéticos, entorno y responsables disponibles; registrar bloqueos de requisitos u oráculos. El hecho de existir un PR no habilita su hito.

Con el SDK de `global.json` disponible en `PATH`, ejecute desde la raíz:

```powershell
dotnet restore SICAFIN.slnx --locked-mode
dotnet format SICAFIN.slnx --verify-no-changes --no-restore
dotnet build SICAFIN.slnx --configuration Release --no-restore -warnaserror
dotnet test --project tests/SICAFIN.Pruebas --configuration Release --no-build -- --filter-trait "Historia=SCRUM-31"
dotnet test --project tests/SICAFIN.Pruebas --configuration Release --no-build -- --filter-not-trait "Categoria=Carga"
```

**Gates por hito:** H32 requiere revisión de #17 y criterios/contrato del SHA resultante; H40 requiere revisión de #15 y criterios de consentimiento, respaldo y permiso verificados; SCRUM-81 requiere revisión de #21 y E01. Los hallazgos y la lista de verificación se registran en la revisión del propio PR; usar *Cambios solicitados* si un hallazgo bloquea. Las correcciones se presentan en PR independientes cuando corresponda y se vinculan con revisión, SHA y resultado de repetición. Los issues #19, #20 y #22 existentes son referencias históricas opcionales, no una puerta adicional. No marcar un hito aprobado por otro PR o por CI de otro SHA.

**Salida de campaña:** todas las filas incluidas tienen al menos un caso trazable aprobado y todos los P0 incluidos pasan; no quedan defectos abiertos críticos o mayores del alcance; objetivos no funcionales aplicables tienen evidencia y resultado; decisiones pendientes bloqueantes están resueltas; responsable funcional, técnico y seguridad emiten sus aprobaciones. Un caso bloqueado, no ejecutado o sin oráculo no cuenta como aprobado. No se aplica un porcentaje de cobertura de código como sustituto de cobertura de comportamiento. Un defecto crítico impide operación segura o integridad; uno mayor impide un comportamiento incluido o su control esencial; otros se clasifican con impacto y prioridad por triage. No se inventan excepciones a esta puerta.

## Evidencia, defectos y regresión por impacto

El registro de ejecución incluye identificador de campaña, fecha, candidato y SHA completo, hito/issue/PR, SDK, SO, configuración sin secretos, datos sintéticos, caso, pasos, resultado observado frente al esperado, estado, evidencia y responsable. Adjuntar salida de pruebas y CI identificando SHA; no confundir un listado de pruebas con su ejecución. Registrar cada fallo y lista de verificación en la revisión del PR con reproducción, impacto, esperado/observado y evidencia sanitizada; solicitar cambios si bloquea, corregir, repetir el caso y seleccionar regresión; conservar historial sin sobrescribir resultados previos. Un issue existente puede enlazarse como referencia, sin exigir uno adicional.

Cambios de sesión/rol: A01–A06 y N03–N04; transporte/certificados: A01–A02 y N03–N04; persistencia o idempotencia: A03, A06 y N01–N03; catálogo/disparadores: N01 y E01 sobre candidato aplicable; interfaz: A01–A02 y A07. Un defecto añade un caso trazado al comportamiento afectado. Los casos financieros y de recuperación de 3.2 se reactivan solo cuando el hito, especificación y oráculo del nuevo producto estén listos.
