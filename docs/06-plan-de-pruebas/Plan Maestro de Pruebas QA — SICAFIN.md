# Plan Maestro de Pruebas QA — SICAFIN

**Código:** PMP-QA-SICAFIN-001
**Versión:** 3.1
**Estado:** Propuesta para revisión técnica y funcional; no constituye un informe de ejecución
**Fecha:** 11 de noviembre de 2026
**Sistema:** SICAFIN — Sistema Contable Financiero para Cajas de Ahorro
**Plataformas:** Windows, Linux y macOS; aplicación de escritorio Avalonia UI 12 / .NET 10 / SQLite con SQLCipher

| Control documental | Valor |
|---|---|
| Propietario | Responsable QA del proyecto — por designar |
| Aprobación técnica | Responsable técnico — pendiente |
| Aprobación funcional | Responsable de la caja/Product Owner — pendiente |
| Próxima revisión | Antes de iniciar la primera ejecución formal o ante un cambio de alcance |
| Clasificación | Uso interno del proyecto; no incluir datos personales ni secretos |

## Documentos del paquete QA

El paquete se utilizará para planificar, diseñar, ejecutar y evaluar las pruebas. Los resultados de ejecución se registrarán por separado y siempre identificarán la versión candidata.

| Documento | Propósito |
|---|---|
| [Catálogo funcional](01-catalogo-casos-prueba.md) | Fichas ejecutables, variantes negativas y comprobaciones de persistencia |
| [Guía de ejecución](02-guia-practica-ejecucion.md) | Preparación, comandos, ejecución y tratamiento de fallos |
| [Tipos de prueba y herramientas](03-matriz-tipos-y-herramientas.md) | Aplicación de los 40 tipos de prueba y selección justificada de herramientas |
| [Trazabilidad RF/RNF](04-matriz-trazabilidad-requisitos.md) | Control de los 28 RF y 26 RNF y de las decisiones del contrato |
| [Cobertura de casos de uso](05-matriz-cobertura-casos-uso.md) | Inventario de 96 CU, reglas, permisos y selección del alcance |
| [Pruebas no funcionales](06-plan-pruebas-no-funcionales.md) | Métodos, cargas, umbrales, seguridad, accesibilidad y recuperación |
| [Datos y oráculos](07-datos-y-oraculos.md) | Conjuntos sintéticos, importes esperados, fechas y decisiones |
| [Plantillas de control y UAT](08-plantillas-control-y-uat.md) | Manifiesto, ejecución, defectos, informe y aceptación de negocio |
| [Revisión de testabilidad](09-revision-testabilidad.md) | Control de cobertura, decisiones y preparación para ejecución formal |
| [Pruebas multiplataforma](10-pruebas-multiplataforma.md) | Matriz Windows/Linux/macOS, 16 fichas MP, accesibilidad nativa y CI por sistema |

## 1. Propósito

Definir cómo se verificará y validará SICAFIN antes de su liberación, asegurando que los procesos financieros, contables, operativos y de seguridad funcionen correctamente, que los datos mantengan su integridad y que los riesgos críticos para una caja de ahorro estén controlados.

La verificación combinará revisión estática, pruebas automáticas, ejecución nativa en Windows, Linux y macOS y aceptación de negocio. Cada conclusión de calidad deberá sostenerse con una evidencia reproducible.

## 2. Objetivos de calidad

1. Verificar el cumplimiento de los requisitos funcionales y reglas de negocio.
2. Garantizar la integridad contable: todo asiento publicado debe conservar igualdad entre débitos y créditos.
3. Confirmar la atomicidad de las operaciones financieras: una operación se registra completa o no produce cambios parciales.
4. Validar autenticación, autorización por rol, auditoría, cifrado y protección de datos.
5. Comprobar los recorridos críticos desde la interfaz real y desde la capa de aplicación.
6. Evaluar usabilidad, accesibilidad, compatibilidad, recuperación y rendimiento.
7. Establecer evidencia objetiva para autorizar o rechazar una liberación.

## 3. Alcance

### 3.1 Incluido

- Autenticación, bloqueo y cierre de sesión.
- Usuarios, roles, permisos y segregación de funciones.
- Socios/clientes, documentos, direcciones y ciclo de vida.
- Productos y cuentas de ahorro; depósitos, retiros, transferencias, cargos, retenciones e intereses.
- Créditos; solicitud, evaluación, aprobación, desembolso, cuotas, mora, provisiones, pagos, reversos y reestructuración.
- Aportes y certificados.
- Caja y ventanilla; apertura, movimientos, arqueo y cierre.
- Contabilidad; catálogo, asientos, periodos, cierres y reversos.
- Reportes, PDF, Excel, respaldos y restauración.
- Configuración por ambiente, persistencia cifrada y migraciones.
- Interfaz Avalonia en Windows, Linux y macOS; navegación, teclado, temas, fuentes, escalado y resoluciones soportadas.
- Distribución, arranque, archivos, permisos, dependencias nativas y recuperación en cada SO/arquitectura ofrecidos.
- Registro de auditoría, manejo de errores y trazabilidad técnica.

### 3.2 Fuera de alcance inicial

- Sistemas externos no integrados al producto.
- Sistemas móviles, navegador y combinaciones de SO/arquitectura no ofrecidas en la distribución de SICAFIN. Windows, Linux y macOS forman parte del alcance de escritorio.
- Pruebas regulatorias certificadas por terceros.
- Pruebas destructivas sobre información productiva real.

Todo elemento excluido deberá registrarse como riesgo o dependencia si afecta la liberación.

## 4. Base de pruebas y control del contrato

La base de pruebas comprende los requisitos RF/RNF, criterios de aceptación de historias, casos de uso, matriz de permisos, reglas financieras, contratos de errores y arquitectura. QA verificará el comportamiento exigido por esa base; los valores esperados se calcularán independientemente de la función evaluada.

| Identificador | Contrato que delimita las pruebas |
|---|---|
| SRC-README | Operaciones de socios, ahorro, cartera, aportes, caja, contabilidad, reportes y garantías de integridad |
| SRC-TEST | Niveles de unidad, integración, arquitectura, presentación y recorridos de negocio |
| SRC-GATE | Análisis Roslyn, compilación estricta, cobertura y Quality Gate de SonarQube |
| SRC-ENV | Ambientes, rutas de datos, configuración y provisión de secretos |
| SRC-PLAT | Distribución multiplataforma de SICAFIN para Windows, Linux y macOS; versiones y arquitecturas en DEC-01 |
| RF/RNF | Los 28 requisitos funcionales y 26 no funcionales de la matriz 04 |
| CU-D* | Los 96 contratos de casos de uso de la matriz 05 |
| CT-AHO | Ciclo de vida, términos, movimientos, bloqueos, retenciones y correcciones de ahorro |
| CT-ERR | Categorías INVALID, NOT_FOUND, CONFLICT, BUSINESS_RULE y FORBIDDEN |

Las referencias técnicas de consulta serán las secciones de arquitectura, estándares, reglas de ahorro y entornos del centro documental. La matriz RF/RNF conservará el identificador del requisito y los vínculos HU/CU para poder revisar un cambio sin perder su trazabilidad.

### 4.1 Alcance de una campaña

El universo de 96 CU constituye un inventario de planificación, no un compromiso automático de ejecución en una sola versión. Antes de la campaña, el responsable funcional asignará a cada RF, RNF y CU una disposición: **Incluido**, **Diferido a otra versión** o **Excluido con aprobación**. Un requisito obligatorio sin decisión permanecerá **Bloqueado**; no se retirará del denominador para mejorar los indicadores.

Cada comportamiento y flujo alternativo incluido tendrá al menos una ficha ejecutable. Una fila de inventario o un identificador propuesto no sustituye esa ficha. Las capacidades de gobierno institucional, cumplimiento, nómina, activos y reportes externos requerirán sus criterios de aceptación y datos aprobados antes de su campaña específica. No se certificará un módulo solo por compartir persistencia o contabilidad con otro.

No se presupone un servicio HTTP, servidor de base de datos, red compartida ni sincronización entre estaciones. La topología de concurrencia deberá constar en la ficha de campaña. La automatización de negocio en proceso y la ejecución de una ventana real se registrarán como evidencias diferentes.

### 4.2 Decisiones previas a la ejecución

| ID | Decisión necesaria | Responsable | Condición de entrada |
|---|---|---|---|
| DEC-01 | Versiones de Windows/Linux/macOS, distribución y escritorio Linux, arquitecturas, backend gráfico, modalidad de entrega, runtime y resolución mínima | Técnico + funcional | Matriz de compatibilidad firmada |
| DEC-02 | Algoritmo de contraseñas, parámetros, política de recuperación y alcance de segundo factor | Técnico de seguridad | Contrato de autenticación versionado; no equiparar costo de bcrypt con iteraciones PBKDF2 |
| DEC-03 | Correspondencia entre roles de negocio, permisos por acción y segregación | Funcional + técnico | Matriz con autorización positiva y negativa para cada acción incluida |
| DEC-04 | Base anual, tasa nominal/efectiva, fechas de devengo y puntos de redondeo por producto | Responsable financiero | Tabla de resultados independiente aprobada |
| DEC-05 | Orden de imputación por canal, tratamiento de multas, cargos y excedentes | Responsable financiero | Desglose esperado por componente |
| DEC-06 | Escala de mora/provisión, vigencia, periodicidad y reglas normativas aplicables | Responsable funcional | Política fechada; no asumir una escala fija por defecto |
| DEC-07 | Alcance transaccional por operación, por registro y por proceso de cierre | Técnico + contador | Fallo total o continuación parcial definidos para cada proceso |
| DEC-08 | Topología y usuarios simultáneos exigidos por RNF-01/RNF-03 | Técnico + funcional | Diseño de carga que identifique procesos, conexiones y almacenamiento |
| DEC-09 | RPO, RTO, custodia, conservación de respaldos y ventana de recuperación | Responsable operativo | Valores aprobados antes del ensayo; se medirán aunque no exista un objetivo acordado |
| DEC-10 | Límites, alertas, conservación y formatos regulatorios | Funcional/cumplimiento | Norma y versión aplicable; valores de la matriz tratados como contrato por validar |
| DEC-11 | Mensajes no especificados y categorías de error por flujo alternativo | Funcional + técnico | Oráculo semántico/código congelado antes de ejecutar |
| DEC-12 | Reglas de cierre diario, mensual/anual y eventual reapertura | Contador + funcional | Calendario, precondiciones, efectos y transiciones aprobados |

Una decisión pendiente bloqueará solamente los casos que dependan de ella y la aceptación del requisito afectado. Las comprobaciones independientes podrán continuar. La decisión no se resolverá copiando el resultado observado como resultado esperado.

## 5. Enfoque de pruebas basado en riesgo

| Prioridad | Tipo de impacto | Ejemplos | Tratamiento |
|---|---|---|---|
| P0 — Crítico | Pérdida/corrupción de dinero o datos, acceso indebido, descuadre contable | desembolso, pago, retiro, cierre, permisos, respaldo | automatización obligatoria, prueba negativa, evidencia y regresión en cada versión |
| P1 — Alto | Proceso principal bloqueado o resultado financiero incorrecto | apertura de cuenta, cálculo de interés, mora, caja | prueba funcional e integración en cada versión candidata |
| P2 — Medio | Función secundaria degradada con alternativa operativa | filtros, exportaciones no críticas, preferencias | regresión dirigida y prueba manual |
| P3 — Bajo | Defecto cosmético sin impacto operativo | alineación, texto, espaciado | revisión visual; no bloquea salvo afectación de accesibilidad |

La prioridad de riesgo se obtiene de **probabilidad × impacto**. Los casos P0 y P1 incluyen camino exitoso, validaciones, permisos, reverso/recuperación y persistencia cuando corresponda al comportamiento.

Para el registro formal se utilizará `Puntuación = Probabilidad (1–5) × Impacto (1–5)`: 20–25 P0, 12–19 P1, 6–11 P2 y 1–5 P3. La detectabilidad se documenta como factor de justificación, pero no altera silenciosamente la fórmula.

### 5.1 Registro inicial de riesgos

| ID | Riesgo | Prob. | Impacto | Puntaje | Nivel | Control de prueba | Responsable |
|---|---|---:|---:|---:|---|---|---|
| R-01 | Transacción financiera y asiento quedan parcialmente registrados | 4 | 5 | 20 | P0 | integración real, fallo inducido y conciliación | Desarrollo + QA |
| R-02 | Débitos y créditos quedan descuadrados | 4 | 5 | 20 | P0 | invariantes, E2E y consulta contable | Desarrollo + QA |
| R-03 | Un rol ejecuta una operación no autorizada | 4 | 5 | 20 | P0 | matriz rol–permiso en UI y handler | QA |
| R-04 | Cálculo de interés, mora o cuota produce importes incorrectos | 3 | 5 | 15 | P1 | valores límite y oráculo independiente | QA + responsable financiero |
| R-05 | Retiro, pago o reverso altera el saldo de forma incorrecta | 4 | 5 | 20 | P0 | estados antes/después y libro de movimientos | QA |
| R-06 | Cierre contable permite operaciones posteriores indebidas | 3 | 5 | 15 | P1 | transición de estados y pruebas negativas | QA |
| R-07 | Respaldo no puede restaurarse o pierde auditoría | 4 | 5 | 20 | P0 | restauración, `integrity_check` y comparación | Responsable técnico + QA |
| R-08 | Secretos o datos personales aparecen en logs/exportaciones | 3 | 5 | 15 | P1 | inspección de artefactos y pruebas negativas | Responsable técnico + QA |
| R-09 | Interfaz funciona headless pero falla en SO/DPI real | 3 | 4 | 12 | P1 | matriz Windows/Linux/macOS, DPI, teclado y render nativo | QA |
| R-10 | Una migración cambia o pierde saldos históricos | 3 | 5 | 15 | P1 | actualización desde versión soportada y conciliación | Desarrollo + QA |

Los puntajes se revisarán antes de cada versión candidata, después de un incidente y cuando cambie arquitectura, regulación o alcance.

## 6. Niveles y tipos de prueba

| Nivel/tipo | Objetivo | Herramienta o técnica | Momento |
|---|---|---|---|
| Unitarias | Reglas de dominio, cálculos y validadores | xUnit, Theory, NSubstitute | cada cambio |
| Integración | EF Core, SQLite/SQLCipher, MediatR, repositorios, migraciones | xUnit y archivos cifrados aislados | cada cambio y CI |
| Arquitectura | Evitar dependencias y patrones prohibidos | NetArchTest y fitness functions | cada cambio |
| UI headless | Bindings, comandos, navegación e interacción | Avalonia Headless | cada cambio de UI |
| E2E de negocio en proceso | Recorridos entre capas con persistencia y contabilidad | xUnit + SQLite/SQLCipher aislado | CI y versión candidata |
| E2E nativo | Flujo completo desde una ventana real, diálogos y UI Automation | ejecución manual; FlaUI UIA3 o Appium tras prueba de viabilidad | versión candidata |
| Sistema manual | Comportamiento en cada sistema soportado y flujos exploratorios | ejecución en QA | por sprint y versión candidata |
| Visual | Temas, DPI, resoluciones, recorte y estados | checklist y capturas comparables | cambios visuales |
| Accesibilidad | Teclado, foco, etiquetas, contraste y lector de pantalla | inspección + Narrador/VoiceOver/Orca según sistema | por sprint/release |
| Seguridad | autenticación, autorización, secretos, cifrado y auditoría | casos negativos y revisión técnica | versión candidata |
| Rendimiento | inicio, respuesta, consultas, lotes, memoria y render | medición repetible con datos representativos | línea base y release |
| Recuperación | respaldo, restauración, fallo transaccional e integridad | simulaciones controladas | versión candidata |
| Aceptación | adecuación a la operación real | UAT con usuarios designados | antes de producción |

## 7. Estrategia por módulo

| Módulo | Escenarios críticos mínimos | Prioridad |
|---|---|---|
| Seguridad | credenciales válidas/inválidas, bloqueo, permisos por ruta y acción, sesión, auditoría | P0 |
| Socios | alta, duplicados, cédula/RUC, edición, aprobación/rechazo, cierre con productos | P1 |
| Ahorros | apertura, depósito, retiro sin saldo, transferencia, interés, retención, reverso, cuenta cerrada/inactiva | P0 |
| Créditos | solicitud, 4-ojos, tabla, desembolso, pago, mora, provisión, reverso, reestructura | P0 |
| Aportes | apertura, compra, dividendos, liquidación y contabilización | P1 |
| Caja | apertura, turno obligatorio, límites, arqueo, faltante/sobrante, cierre y doble operación | P0 |
| Contabilidad | mapeos, partida doble, periodos, fecha valor, cierre, prohibición de editar y asiento espejo | P0 |
| Reportes | totales contra base, filtros, contenido PDF/Excel y datos sensibles | P1 |
| Respaldo | creación, cifrado, `integrity_check`, restauración y comparación origen/destino | P0 |
| Configuración | separación Development/QA/Staging/Production, ausencia de secretos y fail-safe | P0 |

## 8. Diseño y documentación de casos

Cada caso tendrá como mínimo:

- ID único: `CP-<MODULO>-<NNN>`; los identificadores `CP-CU-*` de la matriz son propuestas hasta que exista su ficha detallada.
- requisito o historia vinculada;
- objetivo y prioridad;
- precondiciones y perfil/rol;
- datos de entrada;
- pasos numerados;
- resultado esperado observable;
- resultado obtenido;
- ambiente, versión y ejecutor;
- estado: No ejecutado, Aprobado, Fallido, Bloqueado o No aplica;
- evidencia: captura, log sanitizado, archivo generado o consulta de verificación;
- defecto vinculado, cuando corresponda.

Ejemplo resumido:

| Campo | Valor |
|---|---|
| ID | CP-CAJ-001 |
| Objetivo | Impedir un retiro en efectivo sin turno abierto |
| Precondición | Cajero autenticado; socio y cuenta activa con saldo |
| Acción | Intentar retirar un valor desde ventanilla sin abrir turno |
| Esperado | Operación rechazada con mensaje claro; saldo, caja y contabilidad sin cambios; intento trazable según política |
| Prioridad | P0 |

## 9. Matriz de trazabilidad

QA mantendrá una matriz con la relación:

`Requisito/historia → riesgo → caso de prueba → ejecución → defecto → evidencia`.

Cada comportamiento y error incluido tendrá un caso trazado. Los requisitos P0/P1 incorporarán camino válido, rechazo y fallo de integridad cuando sean aplicables. Los cálculos financieros incluirán valores límite, redondeo, fechas, feriados, cero, máximos permitidos y secuencias repetidas.

## 10. Datos de prueba

- Usar información sintética; no copiar datos personales de producción.
- Mantener conjuntos controlados para cada rol: Administrador, Gerente, Contador y Cajero.
- Crear socios naturales y jurídicos, cuentas en cada estado, créditos sanos/vencidos y periodos abiertos/cerrados.
- Definir una fecha operativa fija para casos automatizados; distinguirla de la marca UTC de auditoría y de la hora local America/Guayaquil.
- Aislar una base por prueba automática y reiniciar la base manual cuando el ciclo lo requiera.
- Versionar únicamente semillas sin secretos ni datos personales.
- Conservar valores esperados de cálculos críticos revisados independientemente.

## 11. Ambientes

| Ambiente | Uso | Condición |
|---|---|---|
| Development | pruebas rápidas del desarrollador | datos desechables |
| QA | ejecución funcional, exploratoria y regresión | base `sicafin-qa.db`, claves exclusivas de QA |
| Staging | homologación y UAT | configuración equivalente a producción, datos sintéticos |
| Production | smoke controlado posterior a despliegue | sin pruebas destructivas |

QA no compartirá base, claves ni carpetas de datos con Development o Production. Las claves se proporcionarán mediante variables de entorno y nunca se adjuntarán a evidencias.

## 12. Ciclo de implementación

### Fase 1 — Preparación y línea base

1. Nombrar responsable QA y aprobadores de negocio.
2. Inventariar requisitos, módulos, roles y riesgos.
3. Ejecutar build, suite completa, cobertura y SonarQube; guardar resultados.
4. Configurar QA y Staging con datos sintéticos.
5. Crear matriz de trazabilidad, repositorio de evidencias y flujo de defectos.

**Salida:** línea base aprobada, ambientes disponibles y riesgos priorizados.

### Fase 2 — Diseño

1. Diseñar casos P0/P1 por módulo.
2. Identificar qué casos se automatizan y cuáles requieren escritorio nativo por sistema/UAT.
3. Preparar datos, resultados contables esperados y checklists.
4. Revisar casos con desarrollo y responsable funcional.

**Salida:** casos revisados y trazabilidad de todos los requisitos críticos.

### Fase 3 — Automatización e integración continua

1. Mantener unitarias, integración y arquitectura en cada cambio.
2. Ejecutar UI headless para bindings, comandos, teclado y navegación.
3. Ejecutar E2E críticos en cada solicitud de integración y la suite completa en la versión candidata.
4. Publicar cobertura, resultados y Quality Gate como artefactos.
5. Añadir una prueba de regresión por cada defecto crítico/alto corregido.

**Salida:** puerta automática estable, repetible y sin pruebas intermitentes aceptadas como normales.

### Fase 4 — Pruebas de sistema

1. Ejecutar smoke test sobre el instalable candidato.
2. Ejecutar regresión funcional según riesgo.
3. Probar Windows, Linux y macOS nativos: DPI, resoluciones, temas, teclado, diálogos, impresión/exportación y ciclo de vida de ventanas.
4. Ejecutar seguridad, recuperación, migración, rendimiento y accesibilidad.
5. Realizar pruebas exploratorias con sesiones de 60–90 minutos por proceso crítico.

**Salida:** informe de ejecución con evidencia y defectos clasificados.

### Fase 5 — UAT y liberación

1. Usuarios de negocio ejecutan escenarios operativos acordados en Staging.
2. QA repite smoke y regresión dirigida después de cada corrección.
3. Se evalúan criterios de salida y riesgos residuales.
4. QA emite recomendación: Aprobado, Aprobado con riesgos aceptados o Rechazado.

**Salida:** acta de aceptación y decisión de liberación.

### Fase 6 — Posproducción

1. Ejecutar smoke no destructivo.
2. Verificar inicio, acceso, versión, conexión, consulta y generación controlada de un reporte.
3. Revisar logs y alertas sin exponer información sensible.
4. Mantener plan de reversión y registrar incidentes.

## 13. Pruebas no funcionales

### 13.1 Rendimiento

Los umbrales aprobables proceden de los RNF importados:

- RNF-01: depósito, retiro y cobro de cuota ≤3 s en Core i5, 8 GB, SSD y hasta 10 usuarios;
- RNF-02: cierre diario ≤5 min con 5.000 socios activos y sin bloquear la estación;
- RNF-03: 10 usuarios concurrentes sin bloqueos de base superiores a 500 ms;
- RNF-10: disponibilidad ≥99,5 % en horario operativo.

La carga, repeticiones, métricas y evidencias se especifican en [`06-plan-pruebas-no-funcionales.md`](06-plan-pruebas-no-funcionales.md). Para síntomas visuales Avalonia se medirán FPS, invalidaciones y tiempos de layout/render antes de optimizar.

### 13.2 Seguridad

- Validar matriz rol–permiso tanto en UI como en handler/servicio.
- Probar fuerza bruta controlada, bloqueo y mensajes que no revelen información.
- Confirmar cifrado de la base y ausencia de claves en código, logs, reportes o capturas.
- Verificar auditoría de operaciones críticas, reversos y cambios de seguridad.
- Revisar que errores no muestren rutas, consultas, trazas o datos sensibles al usuario.
- Comprobar segregación de funciones en aprobación, reversos y reestructuración.

### 13.3 Accesibilidad y usabilidad

- Recorrido completo solo con teclado, orden lógico de foco y foco visible.
- Nombre accesible para campos, botones, iconos y mensajes.
- Contraste y legibilidad en tema claro/oscuro y escalado 100 %, 125 %, 150 % y 200 %.
- Mensajes que indiquen problema y forma de corregirlo.
- Verificación con Narrador en Windows, VoiceOver en macOS y Orca en Linux en login y recorridos P0.

### 13.4 Recuperación y confiabilidad

- Interrupción controlada antes/durante la confirmación de operaciones.
- Reinicio después de cierre inesperado sin transacciones parciales.
- Respaldo cifrado, restauración, `integrity_check` y conciliación de datos.
- Migración desde la versión soportada anterior conservando saldos y auditoría.
- Operaciones repetidas/idempotencia donde corresponda.

## 14. Gestión de defectos

Severidad:

| Nivel | Definición | Ejemplo |
|---|---|---|
| S1 Bloqueante | pérdida/corrupción, vulnerabilidad crítica o proceso P0 imposible | descuadre contable, acceso sin permiso |
| S2 Alta | proceso principal incorrecto sin alternativa segura | cálculo financiero errado |
| S3 Media | función secundaria afectada con alternativa | filtro incorrecto |
| S4 Baja | defecto cosmético o de texto | alineación sin impacto |

Cada defecto incluirá versión, ambiente, precondiciones, pasos mínimos, resultado esperado/actual, frecuencia, evidencia sanitizada, severidad y módulo. QA verificará la corrección y la regresión relacionada antes del cierre. La urgencia de corrección U0–U3 se asignará por separado de la severidad S1–S4 y de la prioridad de prueba P0–P3.

## 15. Criterios de entrada

Una versión puede iniciar pruebas formales cuando:

- compila con cero errores y cero advertencias;
- la suite automática informada por CI está aprobada;
- el alcance y los cambios están identificados;
- el ambiente y los datos están disponibles;
- no hay bloqueo técnico que impida recolectar evidencia;
- el instalable o commit probado está identificado de forma inequívoca.

## 16. Criterios de salida y puerta de liberación

La versión se recomienda para producción solo si:

- 100 % de casos P0 aplicables ejecutados y aprobados;
- 100 % de comportamientos, criterios de aceptación y errores incluidos con al menos un caso aprobado y trazado;
- cero casos obligatorios bloqueados, omitidos o pendientes de ejecución;
- 100 % de casos P1 aplicables ejecutados y aprobados;
- 0 defectos S1 o S2 abiertos;
- 0 regresiones conocidas en integridad contable, seguridad, caja o saldos;
- build sin warnings, suite automática completa y Quality Gate aprobados;
- RNF-19: cobertura de líneas de pruebas unitarias ≥80 % en cada capa Dominio y Aplicación; 100 % de las invariantes financieras identificadas cuentan con casos aprobados, incluidos límites y rechazos; las ramas no cubiertas se revisan explícitamente;
- respaldo/restauración, migración y smoke del instalable están aprobados;
- RNF de preliberación obligatorios aprobados; para disponibilidad mensual, calendario, instrumentación y seguimiento operativo aprobados, sin presentar una ventana futura como medición cumplida;
- UAT aprobada por responsable funcional;
- riesgos residuales documentados con propietario y fecha de tratamiento.

Un porcentaje global alto no compensa el fallo de un escenario P0.

### 16.1 Decisión de liberación

| Decisión | Condición |
|---|---|
| Aprobado | Todos los criterios de salida se cumplen y no existen excepciones |
| Aprobado con riesgo aceptado | Solo hay desviaciones P2/P3; cada una tiene aceptación escrita, responsable y vencimiento |
| Rechazado | Falla cualquier P0, existe un S1/S2 abierto o falta evidencia obligatoria |

QA emite la recomendación; el responsable funcional acepta el riesgo de negocio y el responsable técnico autoriza la promoción. Nadie puede autoaprobar una excepción que le corresponde corregir.

## 17. Métricas

- avance: casos ejecutados / planificados;
- aprobación por prioridad y módulo;
- defectos por severidad, módulo y estado;
- tasa de reapertura;
- defectos escapados a UAT/producción;
- cobertura de requisitos P0/P1;
- duración y estabilidad de la suite automática;
- pruebas intermitentes;
- tiempo medio de corrección y verificación;
- tendencia de cobertura y deuda de SonarQube.

Las métricas se usarán para decidir y mejorar, no para ocultar riesgo con promedios.

## 18. Roles y responsabilidades

| Rol | Responsabilidad |
|---|---|
| Responsable funcional/Product Owner | prioriza riesgos, aclara reglas y acepta UAT/riesgo residual |
| QA | diseña, ejecuta, documenta, reporta y recomienda liberación |
| Desarrollo | previene defectos, mantiene pruebas, corrige y apoya diagnóstico |
| Responsable técnico | valida arquitectura, seguridad, rendimiento y despliegue |
| Usuario de negocio | ejecuta UAT con escenarios reales controlados |

La misma persona puede desempeñar varios roles en un equipo pequeño, pero la aceptación de operaciones críticas debe contar con una revisión independiente cuando sea posible.

## 19. Entregables

1. Plan Maestro de Pruebas aprobado.
2. Matriz de riesgos y trazabilidad.
3. Catálogo de casos y datos de prueba.
4. Resultados automáticos, cobertura y Quality Gate.
5. Evidencias manuales y actas de sesiones exploratorias.
6. Registro de defectos y verificaciones.
7. Informe resumen de pruebas.
8. Acta UAT y recomendación de liberación.

## 20. Checklist de ejecución de una versión candidata

- [ ] Identificar commit, versión e instalable.
- [ ] Ejecutar `dotnet build SICAFIN.sln` sin warnings.
- [ ] Ejecutar suite completa de `SICAFIN.Tests`.
- [ ] Generar cobertura y validar SonarQube.
- [ ] Ejecutar smoke en base QA limpia y en base migrada.
- [ ] Ejecutar recorridos P0: seguridad, caja, ahorro, crédito, contabilidad y respaldo.
- [ ] Validar roles y permisos con cada perfil.
- [ ] Revisar PDF/Excel contra datos persistidos.
- [ ] Ejecutar pruebas visuales, teclado y accesibilidad en Windows, Linux y macOS.
- [ ] Medir escenarios de rendimiento acordados.
- [ ] Probar respaldo/restauración e integridad.
- [ ] Verificar correcciones y regresión.
- [ ] Ejecutar UAT.
- [ ] Emitir informe y decisión de liberación.

## 21. Próximos pasos recomendados

1. Aprobar este plan con responsables técnico y funcional.
2. Congelar alcance RF/RNF/CU y resolver las decisiones que afecten los oráculos.
3. Seleccionar todos los casos P0/P1 aplicables para la regresión crítica y su cobertura de errores.
4. Medir la línea base real de build, pruebas, cobertura y rendimiento.
5. Cerrar primero las riesgos del escritorio nativo por plataforma, seguridad, accesibilidad y recuperación.
6. Verificar que la evidencia automática y el Quality Gate correspondan al mismo commit evaluado.

## 22. Mapa de cobertura funcional

Esta matriz agrupa los contratos de comportamiento para el catálogo funcional. La traza RF/RNF/CU ampliará el detalle en las matrices 04 y 05.

| ID de cobertura | Comportamiento verificable | Fuente | Riesgo | Nivel mínimo | Casos de diseño |
|---|---|---|---|---|---|
| COB-SEG-01 | Autenticar, bloquear intentos y cerrar sesión | SRC-README: Seguridad | P0 | integración + UI + sistema | CP-SEG-001/002/003/006/007/008/010 |
| COB-SEG-02 | Restringir rutas y operaciones según la matriz rol–permiso aprobada | SRC-README: Seguridad | P0 | integración + UI | CP-SEG-004/005/007/008/009 |
| COB-SOC-01 | Registrar y validar cédula/RUC; controlar ciclo de vida del socio | SRC-README: Socios | P1 | unidad + integración + UI | CP-SOC-001–006 |
| COB-AHO-01 | Abrir cuenta y registrar depósitos/retiros con fecha valor | SRC-README: Ahorros | P0 | integración + E2E | CP-AHO-001/002/003/007/008/015 |
| COB-AHO-02 | Transferir, calcular interés, aplicar cargos/retención y revertir | SRC-README: Ahorros | P0 | unidad + integración + E2E | CP-AHO-004/005/006/009/010/011/012/013/014/016 |
| COB-CRE-01 | Solicitar, evaluar y aprobar crédito con segregación de funciones | SRC-README: Crédito | P0 | integración + UI + E2E | CP-CRE-001/002 |
| COB-CRE-02 | Generar tabla, desembolsar, pagar en orden y revertir | SRC-README: Crédito | P0 | unidad + integración + E2E | CP-CRE-003/004/005/008/009/010/011/012/014 |
| COB-CRE-03 | Calificar mora, provisionar y reestructurar | SRC-README: Crédito | P1 | unidad + integración | CP-CRE-006/007/013 |
| COB-APO-01 | Gestionar cuentas, certificados y dividendos | SRC-README: Aportes | P1 | integración + E2E | CP-APO-001–003 |
| COB-CAJ-01 | Exigir turno abierto y ejecutar apertura, arqueo y cierre | SRC-README: Caja | P0 | integración + UI + E2E | CP-CAJ-001–006 |
| COB-CON-01 | Publicar únicamente asientos balanceados y con mapeo | SRC-README: Contabilidad | P0 | unidad + integración | CP-CON-001/002/006; CP-CRE-012 |
| COB-CON-02 | Bloquear periodos cerrados y corregir mediante asiento espejo | SRC-README: Contabilidad | P0 | integración + E2E | CP-CON-003/004/005/007/008/009 |
| COB-REP-01 | Generar PDF/Excel cuyos datos coincidan con persistencia | SRC-README: Reportes | P1 | integración + sistema | CP-REP-001–004 |
| COB-DAT-01 | Cifrar, respaldar, restaurar y comprobar integridad | SRC-README: Integridad; SRC-ENV | P0 | integración + sistema | CP-DAT-001–005 |
| COB-ENV-01 | Separar datos/configuración y fallar de forma segura sin claves | SRC-ENV | P0 | integración + sistema | CP-ENV-001–003 |
| COB-UI-01 | Operar recorridos críticos con teclado y render nativo soportado | SRC-TEST; DEC-01 | P1 | headless + escritorio nativo por SO | CP-UI-001–004 |
| COB-PLAT-01 | Distribuir, configurar y actualizar en cada SO/arquitectura | SRC-PLAT; SRC-ENV | P1 | integración + sistema nativo | MP-001/002/011 |
| COB-PLAT-02 | Operar interfaz, teclado, accesibilidad, archivos y reportes nativos | SRC-PLAT; COB-UI-01; COB-REP-01 | P1 | headless + sistema + UAT | MP-003/004/005/006/009/013/014 |
| COB-PLAT-03 | Conservar cifrado, precisión, integridad y recuperación por plataforma | SRC-PLAT; RNF-09/11/16/17 | P0 | integración real + sistema | MP-007/008/010/011/012/013 |
| COB-PLAT-04 | Verificar rendimiento, regresión y CI por SO | SRC-PLAT; RNF-01/02/03/19 | P1 | CI + medición nativa | MP-015/016 |

## 23. Catálogo funcional y selección de profundidad

Las 80 fichas funcionales se detallan en [`01-catalogo-casos-prueba.md`](01-catalogo-casos-prueba.md). Cada caso contiene precondiciones, datos, pasos de una sola acción, resultado observable, prioridad y vínculo con una fila `COB-*`.

El catálogo concentra la profundidad en seguridad e integridad financiera. Las matrices 04 y 05 permitirán ampliar la campaña a otros contratos. Cada CU incluido requerirá ficha ejecutable para el flujo principal y sus alternativas declaradas; ninguna fila se declarará aprobada sin ejecución y evidencia. Las variantes de frontera se registrarán por separado para evitar un único resultado que oculte fallos.

## 24. Evidencia y conservación

Para cada ejecución se creará una carpeta lógica identificada como `QA-<versión>-<AAAA-MM-DD>-<corrida>` con:

- manifiesto de versión/commit, ambiente y ejecutor;
- resultados de build y pruebas en formato original;
- matriz de ejecución con estado por caso;
- capturas nombradas con ID del caso y paso;
- logs sanitizados, nunca secretos ni datos personales;
- PDF/Excel/respaldo generado cuando sea el objeto de prueba;
- defectos vinculados e informe de cierre.

La evidencia financiera P0 debe permitir reconstruir precondición, operación y estado final. Una captura aislada sin versión, datos y caso vinculado no se considera evidencia suficiente.

## 25. Historial de cambios

| Versión | Fecha | Cambio | Autor/aprobador |
|---|---|---|---|
| 1.0 | 2026-10-29 | Primera estructura del Plan Maestro | Revisión pendiente |
| 1.1 | 2026-10-29 | Añade control documental, fuentes, supuestos, registro de riesgos, cobertura, catálogo vinculado y reglas de evidencia | Revisión pendiente |
| 2.0 | 2026-10-29 | Amplía trazabilidad RF/RNF/CU, permisos, pruebas no funcionales y selección de regresión | Revisión técnica/funcional pendiente |
| 2.1 | 2026-10-29 | Control de referencias, fórmula de riesgo y oráculos | Revisión pendiente |
| 3.0 | 2026-11-11 | Amplía casos, herramientas, datos, criterios medibles, UAT y control de decisiones; unifica redacción de planificación | Revisión técnica y funcional pendiente |
| 3.1 | 2026-11-11 | Amplía alcance Windows/Linux/macOS; añade matriz de entornos, 16 fichas MP y regresión por plataforma; conserva los IDs funcionales | Revisión técnica y funcional pendiente |

## 26. Puertas de calidad y responsabilidades de evidencia

| Puerta | Comprobación | Evidencia requerida | Efecto |
|---|---|---|---|
| G-01 Roslyn/compilación | Cero errores y advertencias; reglas CA/IDE y estilo revisadas; supresiones justificadas | Registro de compilación del commit | Bloqueante |
| G-02 Pruebas | Suite seleccionada sin fallos ni omisiones obligatorias; separar unidad, integración, headless y negocio | TRX, selección y duración | Bloqueante |
| G-03 Cobertura | Coverlet en OpenCover; RNF-19 por capa y cobertura conductual de invariantes | XML original y reporte legible | Bloqueante según RNF-19; no sustituye trazabilidad |
| G-04 SonarQube | Estado final PASSED del análisis del commit; hallazgos críticos/altos resueltos y hotspots revisados | ID de análisis, versión del perfil y condiciones del gate | Bloqueante |
| G-05 Sistema | Smoke, P0/P1, interfaz nativa, integridad, restauración y migración aplicables | Registro por caso y manifestación de la versión | Bloqueante |
| G-06 Aceptación | RNF obligatorios y UAT aprobados; cero S1/S2 abiertos | Informe de cierre y acta de negocio | Bloqueante |

GitHub Actions orquestará restauración, compilación, pruebas y publicación de artefactos. SonarQube podrá ejecutarse en un servidor accesible al agente o como análisis controlado independiente: en ambos casos se exigirá su resultado final para el mismo commit. Enviar el análisis no significa que el servidor haya terminado de evaluarlo. Un SonarQube local no se supondrá accesible desde un agente remoto por utilizar localhost.

Los umbrales del perfil Sonar se congelarán en el manifiesto; no se modificarán para hacer aprobar una campaña. El registro especificará qué comprobaciones son automáticas y cuáles requieren verificación del responsable QA. Una ventana nativa requerirá sesión gráfica disponible; un resultado headless no certificará el escritorio real.

Ante una prueba intermitente se conservará el primer fallo y se permitirá una repetición diagnóstica. Si cambia el resultado, se abrirá defecto de estabilidad con responsable y plazo. Una prueba P0/P1 en cuarentena requerirá evidencia alternativa equivalente y no se contabilizará como aprobada por haber sido omitida.

## 27. Capacidad, calendario y replanificación

El cronograma se estimará después de fijar alcance y datos. Para una campaña con un QA dedicado, un desarrollador de apoyo y disponibilidad del contador y cajero de negocio se propone la siguiente reserva de esfuerzo, sujeta a aprobación:

| Etapa | Esfuerzo orientativo | Dependencia de salida |
|---|---:|---|
| Contrato, riesgos, ambiente y datos | 2–3 jornadas QA | Alcance y decisiones de los casos seleccionados |
| Diseño/revisión de casos y oráculos | 3–5 jornadas QA | Fichas revisadas por módulo |
| Ejecución funcional e integración | 4–6 jornadas QA | Resultados y defectos reproducibles |
| No funcionales, nativo y recuperación | 3–4 jornadas QA | Mediciones y restauración verificadas |
| Repruebas, regresión y UAT | 2–4 jornadas QA | Criterios de salida y acta |

Estas 14–22 jornadas representan esfuerzo de QA, no una fecha de entrega ni el tiempo de corrección de desarrollo. Se recalcularán con el número de variantes, ambientes y defectos; se reservará capacidad para repruebas. Los módulos adicionales del inventario de 96 CU se estimarán por separado.

Se suspenderá la campaña afectada ante corrupción, descuadre, fuga de secretos, pérdida del aislamiento o smoke bloqueante. Se preservará evidencia y se retomará con una nueva versión identificada, datos restablecidos y smoke aprobado. El resto del alcance podrá continuar si mantiene independencia comprobable.

## 28. Técnicas y criterios de selección

- Límites: mínimo −0,01, mínimo, mínimo +0,01; disponible −0,01, disponible, disponible +0,01; importes con 0, 2 y 3 decimales; fechas anterior, exacta y posterior al corte.
- Equivalencia: dato válido, ausente, mal formado, duplicado y referencia inexistente.
- Decisiones: permiso × sesión × turno propio abierto × periodo abierto × saldo disponible; cubrir cada causa de rechazo de forma aislada y combinar únicamente interacciones de riesgo.
- Estados: recorrer cada transición permitida incluida y los intentos prohibidos relevantes; comprobar el estado persistido después de reiniciar.
- Combinaciones: selección por pares por perfil de SO, DPI, tema y tamaño; todos los perfiles críticos tendrán al menos una ejecución nativa completa.
- Regresión: cambio en cálculos → ahorro, crédito, contabilidad y reportes; cambio en seguridad → autenticación, permisos y todo flujo financiero; cambio de esquema → migración, restauración, integridad y consultas; cambio visual → headless, teclado y escritorio nativo por SO.

No se ejecutará el producto cartesiano de todos los parámetros. Los casos P0/P1 tendrán mayor profundidad; las funciones de consulta de bajo riesgo utilizarán clases representativas. Las sesiones exploratorias tendrán misión, límite de 60 minutos y registro de áreas cubiertas y pendientes.

## 29. Referencias metodológicas

El diseño seguirá la priorización por riesgo y técnicas de [ISTQB CTFL 4.0.1](https://istqb.org/wp-content/uploads/2024/11/ISTQB_CTFL_Syllabus_v4.0.1.pdf), y el control de documentación de [ISO/IEC/IEEE 29119-3:2021](https://www.iso.org/standard/79429.html). Estas referencias organizan el proceso; no constituyen una certificación del producto.

La aplicación de accesibilidad de WCAG 2.2 A/AA al software de escritorio se delimitará con [WCAG2ICT del W3C](https://www.w3.org/TR/wcag2ict-22/), guía informativa para tecnologías no web. Los métodos técnicos y sus limitaciones se detallan en la matriz de herramientas.


## 30. Condiciones de la campaña multiplataforma

Se aplicará el [plan multiplataforma](10-pruebas-multiplataforma.md). Los 80 casos funcionales comunes conservarán su identificador; los 16 MP cubrirán diferencias de distribución, sistema operativo, arquitectura, archivos, interfaz, cifrado y herramientas. El alcance incluirá al menos un perfil nativo de Windows, Linux y macOS y todas las combinaciones adicionales ofrecidas en la distribución.

GitHub Actions planificará trabajos por SO para compilación/Roslyn, pruebas, integración SQLCipher y headless. La ventana nativa, accesibilidad e impresión requerirán evidencia propia en cada sistema. Los artefactos, TRX y cobertura se distinguirán por SO/arquitectura/commit; ningún promedio compensará un fallo financiero o de seguridad de una plataforma.

Antes de liberar, cada perfil ofrecido tendrá todos sus P0/P1 y MP aplicables aprobados, restauración verificada, UAT correspondiente y cero defectos S1/S2 abiertos. Los objetivos de rendimiento no se rebajarán por cambiar de SO; la equivalencia de hardware y el alcance de cada umbral se aprobarán antes de medir. La falta de entorno bloqueará su campaña, sin declarar ese perfil aprobado por resultados de otro.

El esfuerzo de 14–22 jornadas de la sección 27 se reestimará para incluir preparación de tres entornos, variantes nativas, arquitecturas y repruebas; no se asumirá el mismo calendario al ampliar plataformas. Se aplicará la selección de regresión por impacto y riesgo del documento 10, sin reescribir las reglas financieras comunes.
