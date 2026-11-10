# Plan Maestro de Pruebas QA — SICAFIN

**Código:** PMP-QA-SICAFIN-001
**Versión:** 2.1
**Estado:** En revisión; cobertura y detalle de casos pendientes de completar
**Fecha:** 29 de octubre de 2026
**Sistema:** SICAFIN — Sistema Contable Financiero para Cajas de Ahorro
**Plataforma:** Aplicación de escritorio Avalonia UI 12 / .NET 10 / SQLite con SQLCipher

| Control documental | Valor |
|---|---|
| Propietario | Responsable QA del proyecto — por designar |
| Aprobación técnica | Responsable técnico — pendiente |
| Aprobación funcional | Responsable de la caja/Product Owner — pendiente |
| Próxima revisión | Antes de iniciar la primera ejecución formal o ante un cambio de alcance |
| Clasificación | Uso interno del proyecto; no incluir datos personales ni secretos |

## Documentos del paquete QA

La raíz contiene el plan y sus documentos de trabajo. `revisiones/` reúne los dictámenes históricos y el vigente. `fuentes/` conserva la entrega técnica original utilizada para elaborar el plan, incluidos sus diagramas, hojas de cálculo y herramientas de validación.

Las carpetas `fuentes/` y `revisiones/` se conservan localmente y están excluidas de esta publicación.

| Documento | Propósito |
|---|---|
| [`01-catalogo-casos-prueba.md`](01-catalogo-casos-prueba.md) | 36 casos críticos ejecutables |
| [`02-guia-practica-ejecucion.md`](02-guia-practica-ejecucion.md) | procedimiento para preparar, ejecutar y evidenciar QA |
| [`04-matriz-trazabilidad-requisitos.md`](04-matriz-trazabilidad-requisitos.md) | 28 RF y 26 RNF importados y reconciliados |
| [`05-matriz-cobertura-casos-uso.md`](05-matriz-cobertura-casos-uso.md) | universo de 96 casos de uso y selección de regresión |
| [`06-plan-pruebas-no-funcionales.md`](06-plan-pruebas-no-funcionales.md) | rendimiento, seguridad, recuperación, integridad y cumplimiento |

## 1. Propósito

Definir cómo se verificará y validará SICAFIN antes de su liberación, asegurando que los procesos financieros, contables, operativos y de seguridad funcionen correctamente, que los datos mantengan su integridad y que los riesgos críticos para una caja de ahorro estén controlados.

Este plan complementa la suite automática existente. No reemplaza las pruebas actuales: las organiza dentro de un proceso QA reproducible, trazable y auditable.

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
- Interfaz Avalonia en Windows, navegación, teclado, temas y resoluciones soportadas.
- Registro de auditoría, manejo de errores y trazabilidad técnica.

### 3.2 Fuera de alcance inicial

- Sistemas externos no integrados al producto.
- Plataformas diferentes de Windows mientras no formen parte de la distribución oficial.
- Pruebas regulatorias certificadas por terceros.
- Pruebas destructivas sobre información productiva real.

Todo elemento excluido deberá registrarse como riesgo o dependencia si afecta la liberación.

## 4. Referencias y base existente

- `README.md`: arquitectura, módulos y reglas de integridad.
- `docs/03-estandares-de-codigo/06-estrategia-pruebas.md`: estrategia automática y fitness functions.
- `docs/05-qa-y-sonar/README.md`: puerta de calidad, cobertura y SonarQube.
- `docs/06-entornos-y-configuracion.md`: separación y configuración de ambientes.
- Proyecto `SICAFIN.Tests`: pruebas unitarias, integración, arquitectura, E2E y UI headless.
- Entrega `SICAFIN_entrega_2026-10-27_v4`: backlog, permisos, coherencia, UML, modelo físico y validación reproducible.

Inventario revisado: 283 archivos `*Tests.cs` después de la limpieza local. Los conteos anteriores de 285 archivos y 1.997 métodos son históricos. La cifra oficial de casos ejecutados debe tomarse del resultado de cada corrida, porque las teorías pueden generar varios casos. Este inventario no demuestra que las pruebas pasen.

### 4.1 Fuentes de requisitos y trazabilidad

El plan usa los siguientes identificadores de fuente para evitar casos sin fundamento:

| Fuente | Identificador en este plan | Contenido utilizado |
|---|---|---|
| `README.md` | SRC-README | módulos, operaciones, roles y garantías de integridad |
| `docs/03-estandares-de-codigo/06-estrategia-pruebas.md` | SRC-TEST | niveles automáticos, journeys y reglas de ejecución |
| `docs/05-qa-y-sonar/README.md` | SRC-GATE | build estricto, SonarQube, cobertura y ambiente QA |
| `docs/06-entornos-y-configuracion.md` | SRC-ENV | separación de ambientes, configuración y secretos |
| Tesis, capítulo 3 | RF/RNF/HU/CU | catálogo académico de requisitos e historias |
| Código y pruebas existentes | SRC-CODE | comportamiento comprobable de la versión evaluada |
| `SICAFIN_Product_Backlog.xlsx` | SRC-BACKLOG-V4 | 44 UR, 28 RF, 26 RNF y 108 elementos de backlog |
| `SICAFIN_Matriz_de_Permisos.xlsx` | SRC-PERM-V4 | 96 casos de uso, roles y segregación de funciones |
| `SICAFIN_Matriz_de_Coherencia.xlsx` / JSON | SRC-COH-V4 | precondiciones, resultados, clases, estados, tablas y pruebas por CU |
| `06_validacion` de la entrega | SRC-VAL-V4 | 38 verificaciones, 823 pruebas de base y 857 disparadores catalogados |

**Regla de control:** las 28 filas RF y 26 filas RNF están importadas en [`04-matriz-trazabilidad-requisitos.md`](04-matriz-trazabilidad-requisitos.md), y los 96 CU están enumerados en [`05-matriz-cobertura-casos-uso.md`](05-matriz-cobertura-casos-uso.md). “Cubierto” en la fuente significa trazabilidad de diseño/backlog; solo se considera verificado cuando existe ejecución y evidencia sobre una versión identificada.

### 4.2 Supuestos y decisiones pendientes

| ID | Supuesto o brecha | Tratamiento necesario | Estado |
|---|---|---|---|
| A-01 | El sistema candidato se distribuirá inicialmente para Windows | Confirmar versiones de Windows y arquitectura de CPU soportadas | Pendiente |
| A-02 | RNF-01/RNF-02 fijan 3 s y 5 min; RNF-03 fija 10 usuarios/500 ms | Ejecutar sobre el hardware y volumen definidos; no extrapolar desde otra configuración | Definido, pendiente de medición |
| A-03 | La conformidad de accesibilidad se evaluará contra WCAG 2.2 AA adaptada a escritorio y buenas prácticas de automatización UI | Aprobar alcance y excepciones justificadas | Pendiente |
| A-04 | La tesis propone requisitos que pueden diferir del código actual, por ejemplo Argon2id frente a PBKDF2 | Registrar cada diferencia como brecha; no marcarla aprobada por existencia de código | Abierto |
| A-05 | La concurrencia multiestación y sincronización no se dan por implementadas | Probar únicamente si una versión candidata incluye esos componentes | Abierto |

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
| R-07 | Respaldo no puede restaurarse o pierde auditoría | 3 | 5 | 15 | P1 | restauración, `integrity_check` y comparación | Responsable técnico + QA |
| R-08 | Secretos o datos personales aparecen en logs/exportaciones | 3 | 5 | 15 | P1 | inspección de artefactos y pruebas negativas | Responsable técnico + QA |
| R-09 | Interfaz funciona headless pero falla en Windows/DPI real | 3 | 4 | 12 | P1 | matriz Windows, DPI, teclado y render nativo | QA |
| R-10 | Una migración cambia o pierde saldos históricos | 3 | 5 | 15 | P1 | actualización desde versión soportada y conciliación | Desarrollo + QA |

Los puntajes se revisarán antes de cada versión candidata, después de un incidente y cuando cambie arquitectura, regulación o alcance.

## 6. Niveles y tipos de prueba

| Nivel/tipo | Objetivo | Herramienta o técnica | Momento |
|---|---|---|---|
| Unitarias | Reglas de dominio, cálculos y validadores | xUnit, Theory, NSubstitute | cada cambio |
| Integración | EF Core, SQLite/SQLCipher, MediatR, repositorios, migraciones | xUnit y bases aisladas | cada cambio y CI |
| Arquitectura | Evitar dependencias y patrones prohibidos | NetArchTest y fitness functions | cada cambio |
| UI headless | Bindings, comandos, navegación e interacción | Avalonia Headless | cada cambio de UI |
| E2E de negocio | Recorridos completos con persistencia y contabilidad | suites `E2EJourneys` | CI y versión candidata |
| Sistema manual | Comportamiento en Windows y flujos exploratorios | ejecución en QA | por sprint y versión candidata |
| Visual | Temas, DPI, resoluciones, recorte y estados | checklist y capturas comparables | cambios visuales |
| Accesibilidad | Teclado, foco, etiquetas, contraste y lector de pantalla | inspección + Narrador de Windows | por sprint/release |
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

Ningún requisito P0/P1 se considerará terminado si no tiene al menos un caso positivo y uno negativo. Los cálculos financieros incluirán valores límite, redondeo, fechas, feriados, cero, máximos permitidos y secuencias repetidas.

## 10. Datos de prueba

- Usar información sintética; no copiar datos personales de producción.
- Mantener conjuntos controlados para cada rol: Administrador, Gerente, Contador y Cajero.
- Crear socios naturales y jurídicos, cuentas en cada estado, créditos sanos/vencidos y periodos abiertos/cerrados.
- Definir una fecha operativa fija para casos automatizados.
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
2. Identificar qué casos se automatizan y cuáles requieren Windows real/UAT.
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
3. Probar Windows real: DPI, resoluciones, temas, teclado, diálogos, impresión/exportación y ciclo de vida de ventanas.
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
- Verificación con Narrador de Windows en login y recorridos P0.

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

Cada defecto incluirá versión, ambiente, precondiciones, pasos mínimos, resultado esperado/actual, frecuencia, evidencia sanitizada, severidad y módulo. El desarrollador no cierra el defecto: QA verifica la corrección y la regresión relacionada.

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

- 100 % de casos P0 ejecutados y aprobados;
- ≥ 95 % de casos P1 aprobados y el resto con riesgo aceptado formalmente;
- 0 defectos S1 o S2 abiertos;
- 0 regresiones conocidas en integridad contable, seguridad, caja o saldos;
- build sin warnings, suite automática completa y Quality Gate aprobados;
- cobertura de código no disminuye sin justificación y los componentes críticos tienen cobertura específica;
- respaldo/restauración, migración y smoke del instalable están aprobados;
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
- [ ] Ejecutar pruebas visuales, teclado y accesibilidad en Windows.
- [ ] Medir escenarios de rendimiento acordados.
- [ ] Probar respaldo/restauración e integridad.
- [ ] Verificar correcciones y regresión.
- [ ] Ejecutar UAT.
- [ ] Emitir informe y decisión de liberación.

## 21. Próximos pasos recomendados

1. Aprobar este plan con responsables técnico y funcional.
2. Crear la matriz de trazabilidad con los requisitos actuales.
3. Seleccionar los primeros 20–30 casos P0 para regresión oficial.
4. Medir la línea base real de build, pruebas, cobertura y rendimiento.
5. Cerrar primero las brechas de Windows nativo, seguridad, accesibilidad y recuperación.
6. Integrar la puerta automática al flujo de integración del repositorio.

## 22. Mapa inicial de cobertura

Esta matriz identifica comportamientos derivados de fuentes técnicas disponibles. No sustituye la importación fila por fila de RF/RNF/HU/CU.

| ID de cobertura | Comportamiento verificable | Fuente | Riesgo | Nivel mínimo | Casos iniciales |
|---|---|---|---|---|---|
| COB-SEG-01 | Autenticar, bloquear intentos y cerrar sesión | SRC-README: Seguridad | P0 | integración + UI + sistema | CP-SEG-001–003 |
| COB-SEG-02 | Restringir rutas y operaciones por 4 roles/19 permisos | SRC-README: Seguridad | P0 | integración + UI | CP-SEG-004 |
| COB-SOC-01 | Registrar y validar cédula/RUC; controlar ciclo de vida del socio | SRC-README: Socios | P1 | unidad + integración + UI | CP-SOC-001–003 |
| COB-AHO-01 | Abrir cuenta y registrar depósitos/retiros con fecha valor | SRC-README: Ahorros | P0 | integración + E2E | CP-AHO-001–003 |
| COB-AHO-02 | Transferir, calcular interés, aplicar cargos/retención y revertir | SRC-README: Ahorros | P0 | unidad + integración + E2E | CP-AHO-004–006 |
| COB-CRE-01 | Solicitar, evaluar y aprobar crédito con segregación de funciones | SRC-README: Crédito | P0 | integración + UI + E2E | CP-CRE-001–002 |
| COB-CRE-02 | Generar tabla, desembolsar, pagar en orden y revertir | SRC-README: Crédito | P0 | unidad + integración + E2E | CP-CRE-003–005 |
| COB-CRE-03 | Calificar mora, provisionar y reestructurar | SRC-README: Crédito | P1 | unidad + integración | CP-CRE-006–007 |
| COB-APO-01 | Gestionar cuentas, certificados y dividendos | SRC-README: Aportes | P1 | integración + E2E | CP-APO-001 |
| COB-CAJ-01 | Exigir turno abierto y ejecutar apertura, arqueo y cierre | SRC-README: Caja | P0 | integración + UI + E2E | CP-CAJ-001–003 |
| COB-CON-01 | Publicar únicamente asientos balanceados y con mapeo | SRC-README: Contabilidad | P0 | unidad + integración | CP-CON-001–002 |
| COB-CON-02 | Bloquear periodos cerrados y corregir mediante asiento espejo | SRC-README: Contabilidad | P0 | integración + E2E | CP-CON-003–004 |
| COB-REP-01 | Generar PDF/Excel cuyos datos coincidan con persistencia | SRC-README: Reportes | P1 | integración + sistema | CP-REP-001–002 |
| COB-DAT-01 | Cifrar, respaldar, restaurar y comprobar integridad | SRC-README: Integridad; SRC-ENV | P0 | integración + sistema | CP-DAT-001–002 |
| COB-ENV-01 | Separar datos/configuración y fallar de forma segura sin claves | SRC-ENV | P0 | integración + sistema | CP-ENV-001–002 |
| COB-UI-01 | Operar recorridos críticos con teclado y render nativo soportado | SRC-TEST; A-01/A-03 | P1 | headless + Windows real | CP-UI-001–002 |

## 23. Catálogo inicial de casos críticos

El detalle operativo se mantiene en [`01-catalogo-casos-prueba.md`](01-catalogo-casos-prueba.md). Cada caso contiene precondiciones, datos, pasos de una sola acción, resultado observable, prioridad y vínculo con una fila `COB-*`.

Este catálogo es la regresión crítica de arranque. La cobertura completa de los 28 RF, 26 RNF y 96 CU se controla mediante las matrices `04` y `05`. Cada CU Highest/High debe convertirse en casos ejecutables antes de entrar en la corrida formal; ninguna fila se declara aprobada sin ejecución y evidencia.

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
| 1.0 | 2026-10-29 | Primera estructura del Plan Maestro | Codex; aprobación pendiente |
| 1.1 | 2026-10-29 | Añade control documental, fuentes, supuestos, registro de riesgos, cobertura, catálogo vinculado y reglas de evidencia | Codex; aprobación pendiente |
| 2.0 | 2026-10-29 | Integra la entrega v4: 28 RF, 26 RNF, 96 CU, permisos, pruebas no funcionales, reconciliación de arquitectura y selección de regresión | Codex; revisión técnica/funcional pendiente |
| 2.1 | 2026-10-29 | Corrige referencias RF/RNF, fórmula de riesgo, estado documental, inventario y control de oráculos; registra contradicciones de disponibilidad y cobertura | Codex; aprobación pendiente |
