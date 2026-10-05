# Plan de revisión funcional, UX/UI y limpieza por módulos

Fecha: 04/10/2026. Estado: fase 0 documentada y revisión transversal de fase 1 ejecutada; regresiones por consumidor continúan en fases 2–12. Las fases funcionales están pendientes; este documento no certifica que todos los módulos funcionen.

## 1. Objetivo y alcance acordado

Recorrer SICAFIN módulo por módulo, ejecutar sus flujos con datos de prueba persistentes, corregir los fallos, mantener coherencia UX/UI y comprobar el cumplimiento de `docs`.

- Frontend: `SICAFIN.Desktop` dentro de este repositorio. Limpiar aquí código muerto, duplicación innecesaria, estilos dispersos, bindings rotos y datos de negocio quemados.
- Otras capas: intervenir en Application, Domain, Infrastructure y Tests cuando un defecto funcional o una regla documentada incumplida lo requiera. Registrar la causa y el alcance; no convertirlo en una limpieza general del backend.
- Conservar los cambios locales del trabajo visual anterior. No sobreescribir sus planes ni tomar sus capturas como aceptación funcional de esta revisión.
- El usuario autoriza dejar datos de prueba en desarrollo. No vaciar la base al terminar ni eliminar registros financieros para repetir escenarios.
- Crear los datos operativos mediante los flujos y comandos reales. No introducir mocks en la ejecución normal ni escribir saldos directamente en SQL para aparentar que funciona.
- Trabajar en cambios pequeños y verificables por módulo. Las correcciones de componentes compartidos necesitan regresión en sus consumidores.

## 2. Documentación de referencia y reglas de aceptación

| Fuente local | Aplicación en esta revisión |
|---|---|
| `docs/README.md`, `docs/01-arquitectura/README.md` | Índice normativo y límites de capas. |
| `docs/01-arquitectura/01-principios-y-patrones.md` | KISS, DRY, SOLID, CQRS y composition root único. |
| `docs/01-arquitectura/02-responsabilidades-por-capa.md` | Desktop presenta; Domain protege reglas; Application orquesta; Infrastructure persiste. |
| `docs/01-arquitectura/03-servicios-transversales.md` | Autorización, auditoría, inmutabilidad e integridad transaccional. |
| `docs/01-arquitectura/04-contrato-startup-y-ciclo-vida.md` | Inicio, fallos críticos, liberación de recursos, navegación y scopes de sesión. Su numeración histórica no es la numeración de este plan. |
| `docs/02-plataforma-y-lenguaje/`, `docs/00-convencion-codigo.md` | Precisión decimal, fechas, asincronía, tipado y compilación estricta. |
| `docs/03-estandares-de-codigo/02-cqrs-y-mediatr.md` | Seguir cada acción UI hasta su comando/consulta y handler real. |
| `docs/03-estandares-de-codigo/03-validacion-fluentvalidation.md` | Validaciones de entrada y de dinero; UI coherente con el backend. |
| `docs/03-estandares-de-codigo/04-manejo-resultados-y-errores.md` | Mensajes de resultado fallido; no confundir error con vacío ni mostrar éxito antes de persistir. |
| `docs/03-estandares-de-codigo/05-persistencia-efcore-sqlite.md` | Lecturas, transacciones y SQLite cifrado. |
| `docs/03-estandares-de-codigo/06-estrategia-pruebas.md` | Pruebas unitarias, integración y arquitectura; suite verde antes de integrar. |
| `docs/04-referencia-fineract/01-mapa-conceptual-fineract.md` | Contratos de socios, caja, ahorro, DPF, aportes, crédito, contabilidad y fecha operativa. |
| `docs/04-referencia-fineract/02-analisis-cliente-socio.md` | Estados del socio, identificadores, direcciones, familiares, cargos y oficial. |
| `docs/05-qa-y-sonar/README.md` | Build, tests y Quality Gate para integración. |
| `docs/06-entornos-y-configuracion.md` | Entorno explícito, precedencia de configuración y ubicación real de la base. |
| `SICAFIN.Desktop/GUIA-VISUAL-UI.md` y planes/validaciones UI existentes | Continuidad del diseño y límites de lo que ya se comprobó. |

Invariantes: dinero en decimal; redondeo financiero documentado; fecha operativa mediante el contrato del sistema; efectivo con turno abierto; debe = haber; estados y permisos válidos; reversos para corregir operaciones financieras confirmadas; ninguna regla financiera duplicada en code-behind.

Si documentos y código se contradicen, abrir incidencia con ambas referencias y comprobar el comportamiento esperado. Una afirmación histórica de «implementado» no sustituye una prueba. No crear funcionalidad nueva solo porque un ejemplo genérico de C# mencione un concepto.

## 3. Hallazgos iniciales que condicionan el plan

1. Aplicación .NET 10/Avalonia 12, con proyectos separados y una suite amplia de pruebas Desktop, Application, Domain y persistencia. SDK local observado: 10.0.401.
2. Los registros UI anteriores reconocen validación headless, con sustitutos, y límites en navegación nativa, escalado Windows y operaciones persistentes. Se reutilizan como antecedentes, no como prueba de extremo a extremo.
3. `Shell/ShellNavigator.Rutas.cs` comparte pantallas entre DPF y ahorros; entre liquidación y mantenimiento; y entre cartera, reestructuración y recuperación. Compartir pantalla no demuestra un fallo, pero exige revisar modo inicial, acción visible, filtros, parámetros y resultado de cada entrada.
4. `AhorroAperturaViewModel` sí contiene envío de `ConstituirDpf`. No declarar DPF ausente por falta de una vista exclusiva.
5. La búsqueda inicial encontró `NotSupportedException` en conversores unidireccionales `ConvertBack`. No considerarlos automáticamente botones sin implementar ni eliminarlos sin analizar su uso.
6. Hay cambios locales previos en documentos visuales y HomeView. Deben conservarse y distinguirse de los cambios de esta revisión.
7. Se identificó la ventana nativa SICAFIN y se observó el tablero con sesión Administrador. La primera captura falló por falta de destino y respondió tras activar la ventana. No se ejecutaron operaciones de negocio en esta inspección.
8. Development y Production pueden resolver el mismo nombre predeterminado `sicafin.db` según docs. Antes de escribir datos se comprobarán entorno efectivo y ruta absoluta; el título «SICAFIN» y una sesión abierta no bastan.

## 4. Método obligatorio para cada módulo

1. **Contrato**: enumerar requisitos de docs, estados, reglas, permisos y dependencias.
2. **Inventario**: rutas, vistas, controles, ViewModels, acciones visibles, comandos/consultas, handlers y pruebas existentes. Asignar un caso a cada botón y entrada del menú.
3. **Prueba inicial**: ejecutar flujos reales antes de corregir; registrar pasos, esperado, observado y datos/IDs usados.
4. **Corrección**: arreglar causa, ajustar UX/UI y limpiar únicamente código relacionado cuyo desuso esté demostrado.
5. **Verificación**: repetir el caso fallido, casos de borde, persistencia y regresión de componentes afectados.
6. **Cierre**: registrar evidencia, fallos pendientes, archivos cambiados y estado real del módulo. Un bloqueo de caja, permisos o contabilidad se resuelve en su dependencia antes de continuar el flujo.

Para cada pantalla comprobar: abrir desde menú y acceso contextual; encabezado y selección correctos; buscar/filtrar/ordenar/paginar; crear/editar/consultar; guardar/cancelar/cerrar; Enter/Escape/Tab; diálogos; calendario; carga/vacío/error/datos; permisos; doble clic/envío repetido; datos conservados ante error; recarga al volver; cambio de socio/registro sin contaminación del anterior.

UX/UI: claro/oscuro/sistema, contraste, foco visible, mensajes legibles, orden de tabulación, etiquetas accesibles, textos largos, scroll y popups. Verificar ventana amplia y estrecha; escalados Windows 100/125/150 % cuando estén disponibles, registrando los realmente probados. No sustituir prueba nativa por una imagen renderizada.

Verificar el bus de comandos MediatR cuando corresponda: binding → CanExecute → ViewModel → comando/consulta → auditoría/autorización/validación → handler → transacción → resultado → actualización de UI. Un botón que muestra un toast sin cambio persistente no pasa.

## 5. Datos de prueba persistentes y trazabilidad

- Identificador de campaña: `QA-UX-20261004`; añadir sufijos por módulo/caso en nombres, descripciones o referencias donde el formato lo permita.
- Nombres inequívocamente ficticios; correos con dominio reservado `example.com`. Identificaciones sintéticas compatibles con la validación cuando se necesiten; no reutilizar datos personales de terceros.
- Reutilizar un conjunto pequeño de socios y productos; crear registros separados para estados terminales, duplicados, saldos límite y cierres. No cerrar la cuenta principal antes de terminar sus operaciones.
- Mantener un registro de IDs, números de socio/cuenta/crédito/turno/asiento, fecha operativa, montos, usuario de prueba y resultado. No registrar contraseñas ni claves de cifrado.
- Obtener totales iniciales: base de desarrollo ya tiene datos. Comparar variaciones por los IDs de prueba y no atribuir totales globales a la campaña.
- Casos de dinero: cero, negativo, más de dos decimales, mínimo admitido, saldo exacto, exceso de saldo, monto válido y límites del producto. Esperados calculados según reglas documentadas.
- Casos de fechas: rango invertido, feriado, fin de semana, fin de mes, vencimiento y fecha bloqueada. Usar mecanismos existentes de fecha operativa/fixtures para pruebas temporales; no cambiar el reloj de Windows.
- Fallos inducidos y pruebas automatizadas destructivas en bases temporales aisladas. Los registros funcionales válidos de desarrollo sí permanecen.
- Confirmar lectura del registro tras salir de la pantalla y, en hitos de fase, tras reiniciar la aplicación.

## 6. Fases y orden de ejecución

### Fase 0 — Línea base y matriz completa

**Estado al 04/10/2026: diagnóstico completado.** Evidencia y matrices en [QA/fase0/INFORME-FASE-0.md](QA/fase0/INFORME-FASE-0.md). Development y base efectiva confirmados; 71 rutas clasificadas, 54 vistas, acciones y bus inventariados. Build correcto; suite 1043/1053, con 10 fallos reproducibles pendientes. Retirar abre Depositar sin contexto en la prueba nativa; priorizado para fase 1. El cierre diagnóstico no equivale a aprobación funcional ni a gate de integración verde.

**Trabajo:** confirmar configuración y base; identificar versión de la app abierta frente al código actual; inventariar todas las rutas, vistas y acciones; asociarlas a docs y pruebas; ejecutar build/suite inicial y registrar fallos previos; verificar herramienta nativa y logs. Revisar diferencias entre planes visuales y archivos reales.

**Entrega:** matriz requisito → ruta/pantalla → acción → caso de uso → prueba → evidencia; inventario de datos iniciales y backlog priorizado. Estado por caso: pendiente, pasa, falla, bloqueado o no aplica con justificación.

**Cierre:** entorno Development confirmado antes de persistir datos, base identificada, línea base reproducible y ninguna ruta sin clasificación. No declarar aprobado un módulo por tener pruebas con mocks.

### Fase 1 — Acceso, sesión, navegación y controles compartidos

**Trabajo:** login válido/erróneo, validaciones, bloqueo según contrato, logout, reapertura, aislamiento de sesión, navegación por módulos y accesos rápidos, búsqueda global, notificaciones y apariencia persistida. Probar modales, selector de socio, formularios, wizard, fechas, tablas, paginación y avisos comunes en consumidores reales.

**Casos:** rutas inexistentes o sin permisos; entrar/salir de fichas; cambio de tema con popup abierto; respuesta tardía después de navegar; cancelación y doble envío; selector por Enter/doble clic; error de carga con reintento. Cambio de contraseña y administración de permisos en usuarios exclusivos de prueba mediante el canal permitido, respetando restricciones de automatización.

**Cierre:** navegación coherente, ningún cierre inesperado, sesión anterior no contamina la siguiente y controles comunes funcionan en ambos temas. La verificación inicial de login no sustituye la matriz completa de roles de fase 2.

### Fase 2 — Administración y configuración operativa

**Submódulos, en orden:** sucursales → personal/oficiales → usuarios/roles → terminales de caja → productos de ahorro/aporte/crédito → medios de pago/cargos/calendario/riesgo. Inspeccionar también configuración de procesos; ejecutar cierres más adelante.

**Trabajo:** altas, edición disponible, consultas, búsqueda y activación/desactivación conforme a contratos; campos obligatorios; unicidad; jerarquía de sucursales sin ciclos; personal referenciado; parámetros mínimos/máximos; catálogo activo que alimenta formularios reales; mapeos contables necesarios.

**Casos:** rol sin permiso, cajero, contador, gerente y administrador según permisos efectivos; desactivar un elemento en uso; producto inactivo; parámetros incoherentes; filtro sin resultados; medio efectivo vs transferencia/cheque y sus referencias.

**Cierre:** precondiciones operativas disponibles y persistentes. Ningún ID de sucursal, producto, usuario, medio o cuenta contable fijo en el frontend sustituye la selección real. Matriz de permisos confirmada en UI y en el caso de uso.

### Fase 3 — Socios y su ecosistema

**Trabajo:** padrón, registro, edición, ficha e historial. Personas naturales/jurídicas según capacidad documentada, cédula/RUC/pasaporte; identificación secundaria; direcciones; familiares/referencias; oficial; cargos y abonos. Ciclo Pendiente → Activo/Rechazado y Activo → Suspendido → Activo, Cerrado/Retirado en registros separados.

**Casos:** identificación duplicada/inválida, campos vacíos, volver entre pasos conservando datos, cancelar sin alta, un único registro al doble envío, una dirección activa por tipo, transición inválida, cierre con obligaciones y restricciones del oficial. Cobro en efectivo se completa después de disponer de turno en fase 4.

**Cierre:** crear y reencontrar socios después de reinicio; ficha/lista/historial consistentes; selector usa el socio correcto en módulos consumidores. Registrar expresamente las restricciones que impidan una transición.

### Fase 4 — Caja y ventanilla

**Trabajo:** apertura de turno, ventanilla, selección de caja/cajero, ingresos/egresos, consulta e historial. Preparar turnos para captaciones y créditos. Probar arqueo y cierre en turnos secundarios; mantener el turno principal abierto hasta terminar operaciones dependientes.

**Casos:** apertura duplicada, caja no autorizada/inactiva, efectivo sin turno, turno de otro usuario/sucursal, fondos insuficientes, doble movimiento, conteo por denominaciones, diferencia cero/sobrante/faltante, cierre repetido y operación posterior al cierre.

**Cierre:** fondos y movimientos se reconcilian; errores no crean operaciones parciales; caja refleja los movimientos de negocio. Repetir conciliación final tras fases 5–9 antes de cerrar el turno principal.

### Fase 5 — Ahorros a la vista y mantenimiento

**Trabajo:** apertura, ficha, depósitos, retiros, movimientos, cargos, capitalización/retención y cierre/liquidación conforme a los comandos disponibles. Comprobar entradas de menú que comparten mantenimiento.

**Casos:** socio no activo, cuenta duplicada según contrato, producto inactivo, saldo mínimo, retiro igual/mayor al disponible, efectivo sin turno, transferencia/cheque sin referencia/banco, límites de precisión, cargo válido/inválido, capitalización repetida según política, cierre con saldo.

**Cierre:** depósito/retiro altera saldo y movimiento exactamente una vez; efectivo concuerda con caja y asiento; tasa y parámetros provienen de datos reales; cuenta recuperable tras reinicio. Un saldo mostrado en memoria no es evidencia suficiente.

### Fase 6 — Depósitos a plazo fijo

**Trabajo:** probar individualmente `DepositoPlazoFijo`, `PagosPlazoFijo` e `InteresAnticipado`; constitución con producto/modalidad DPF, plazo en días, vencimiento, consulta, intereses y liquidación admitida. Confirmar que la pantalla reutilizada inicia en el modo correcto.

**Casos:** producto a la vista seleccionado desde DPF, plazo cero/fuera de límites, capital insuficiente, intento antes del vencimiento, vencimiento exacto, pago repetido, cuenta ajena al socio. El nombre «Interés anticipado» debe cotejarse con una capacidad real; no hacerlo equivalente a capitalizar ahorro sin evidencia.

**Cierre:** datos contractuales y operaciones DPF persistentes y conciliados. Una entrada visible sin soporte documentado se registra como brecha y se resuelve de forma explícita; no se disfraza con una pantalla genérica.

### Fase 7 — Aportes y certificados

**Trabajo:** apertura, ficha, compra de certificados, mantenimiento, excedentes/dividendos, liquidación y cierre según producto y dominio.

**Casos:** cantidades y montos inválidos, valor nominal, precisión, medio de pago, compra repetida, aportes de socio no elegible, reparto/pago repetido y cierre con saldo u obligaciones según regla real. Validar que cada alias del menú presenta la operación prometida.

**Cierre:** certificados, saldo, dividendos y movimientos conservan consistencia con caja y contabilidad; resultados reaparecen tras reinicio.

### Fase 8 — Crédito: solicitud, decisión y desembolso

**Trabajo:** solicitud desde menú y ficha de socio, producto, monto/plazo, simulación/tablas, garantes, garantías, aprobación/rechazo y entrega. Crear créditos de prueba separados para rechazo, pago y mora/reestructura.

**Casos:** socio inactivo, producto inactivo, monto/plazo fuera del contrato, garante faltante o no activo, cobertura insuficiente cuando se exija, fecha inhábil, aprobar/rechazar estado incorrecto, desembolsar sin turno, doble aprobación/entrega. Verificar snapshot de tasas/plazos frente a cambios posteriores del producto.

**Cierre:** Solicitado → Aprobado → Activo o Rechazado correctamente; amortización francesa decimal conforme a pruebas financieras; desembolso único, trazable y conciliado. Ficha y bandeja recargan el estado real.

### Fase 9 — Crédito: cobro, cartera y recuperación

**Trabajo:** pagos parciales/completos/excedentes, cargos, reversión del último pago, mora/calificación, pausas, provisión, reasignación, buró, garantes y reestructuración según casos de uso existentes.

**Casos:** imputación Mora → Cargos → Interés → Capital; sobrepago según contrato; reverso de pago no último; cargos LIFO y asiento espejo; rangos A1–E; reestructuración solicitada/aprobada por personas distintas; rechazo y aplicación repetida; conservación de cuotas históricas; respuestas tardías al cambiar crédito.

**Cierre:** saldo/cuotas/transacciones/caja/asientos concuerdan; reglas de cuatro ojos y permisos reales; cada entrada Cartera/Restructuración/Recuperación tiene flujo identificable. Escenarios temporales avanzados en fixtures aislados si el entorno no ofrece fecha operativa ajustable.

### Fase 10 — Contabilidad y cierres

**Trabajo:** plan de cuentas, asiento manual, publicación, libro diario, balance, periodos/candados y contabilización automática de toda la campaña. Ejecutar cierres al final de las operaciones que afectan esas fechas.

**Casos:** cuenta no detalle/inactiva, asiento desequilibrado, partidas inválidas, doble publicación, periodo cerrado, fecha/sucursal bloqueada, modificación de asiento publicado y reversos. Comparar asientos por los IDs/referencias de prueba con los movimientos origen.

**Cierre:** debe = haber, filtros y totales correctos, bloqueos efectivos y ausencia de movimientos financieros sin asiento cuando corresponde. No reabrir periodos ni editar asientos para hacer pasar una prueba.

### Fase 11 — Reportes, tablero, avisos y procesos

**Trabajo:** exportaciones PDF/Excel disponibles: libro diario, balance, cartera y amortización; cancelación de selector de archivo, errores de escritura y apertura del resultado. Procesos/cierre diario, bitácora y reintentos conforme a docs. Revisar tablero y notificaciones con las operaciones ya generadas.

**Casos:** sin datos, rangos inválidos, fechas de borde, selección de socio/crédito/sucursal, permisos, nombre de archivo, totales y formato; ejecución repetida de procesos; fallos sin éxito ficticio; lectura individual/masiva de avisos y navegación a su contexto.

**Cierre:** archivos reales legibles y con datos/totales concordantes; indicadores derivados de consultas reales; ventanas de fecha y alcance explicados; procesos no duplican intereses, provisiones o cierres. Verificar PDF y hojas con herramientas apropiadas al ejecutar esta fase.

### Fase 12 — Limpieza final del frontend y aceptación integral

**Trabajo:** cerrar deuda acumulada, revisar estilos y recursos, rutas/aliases, bindings, code-behind, eventos, cancelaciones, servicios y assets. Eliminar exclusivamente lo demostrado como no consumido tras revisar referencias C#, XAML, DI, ViewLocator, reflexión, recursos y pruebas. Las rutas antiguas pueden ser compatibilidad, no código muerto.

**Datos quemados:** buscar IDs, nombres, saldos, tasas, fechas, series gráficas y listas ficticias que suplanten consultas. Distinguir tokens visuales, constantes de ruta, textos UI, límites de presentación y datos de diseño de datos de negocio. No «limpiar» quitando constantes legítimas ni moviendo mocks al backend.

**Regresión final:** campaña completa socio → turno → apertura/depósito → aporte → crédito aprobado/desembolsado → cobro → asiento/reportes → arqueo/cierre → reinicio y consulta. Repetir restricciones por rol y temas; build/suite completos; Sonar cuando esté configurado y antes de integrar según docs.

**Cierre:** cero fallos bloqueantes/críticos/funcionales mayores, acciones visibles con evidencia, requisitos trazados, datos conservados y pendientes menores documentados. Si una herramienta/entorno impide verificar un requisito, queda «bloqueado/no verificado», nunca «pasa».

## 7. Calidad, evidencias y tratamiento de incidencias

| Prioridad | Ejemplos | Tratamiento |
|---|---|---|
| P0 | Pérdida/corrupción, escritura en entorno equivocado, bypass de permisos | Detener el flujo afectado y corregir antes de continuar. |
| P1 | No arranca, botón principal roto, saldos/asientos inconsistentes, operación duplicada | Bloquea cierre del módulo y sus dependientes. |
| P2 | Filtro incorrecto, estado obsoleto, validación/mensaje defectuoso, acción secundaria fallida | Resolver dentro del módulo antes de aceptarlo. |
| P3 | Alineación/espaciado menor sin impedir uso | Registrar y corregir en la revisión visual correspondiente. |

Por incidencia registrar: ID, módulo/ruta, referencia docs, precondiciones, pasos, esperado/observado, datos de prueba, evidencia, causa, archivos corregidos, prueba de regresión y estado. No atribuir un fallo a «fixture» sin comprobarlo.

Por fase entregar: qué se probó, qué cambió y por qué; datos que quedaron; capturas/resultado de pruebas relevantes; comandos de validación y resumen; limitaciones reales; siguiente módulo. Mantener matriz y registro de datos en documentos de seguimiento dentro de Desktop al iniciar ejecución.

Los tests automatizados deben usar bases aisladas; las pruebas manuales conectadas mantienen la campaña de desarrollo. Añadir regresiones significativas para bugs de estado, persistencia, permisos y dinero. No crear tests que únicamente copien estilos o la implementación.

Comandos de referencia: `dotnet build SICAFIN.sln`; `dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj`; `scripts/run-sonar-local.ps1` cuando exista servidor/token configurado. Registrar versión y resultados actuales, no reutilizar el conteo histórico «512» del README.

## 8. Avance de este plan

### Línea base automatizada obtenida el 04/10/2026

Comando: `dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj --no-restore --verbosity minimal`. Terminó con código 1: **1053 pruebas, 1043 superadas, 10 fallidas, 0 omitidas**; duración reportada de tests: 2 min 29 s. Se compilaron los cinco proyectos como parte del comando. No se ejecutó Sonar ni un build separado de toda la solución.

| Grupo fallido | Cantidad | Observación para investigar |
|---|---:|---|
| `FitnessReglasPresentacionTests.Presentacion_LosSwitchDeEstadoUsanNombresDelDominio` | 1 | Literales Activo/Pagado/Solicitado/Aprobado/Rechazado en `CreditoVinculado.cs`. |
| `AppearanceTests.SinPermisoDeGuardar_ConservaTemaElegidoYAvisa` y `Preferencia_SeConservaAlCrearOtraInstancia` (System/Dark/Light) | 4 | `InvalidOperationException`: acceso a objeto Avalonia desde hilo distinto, en `AppearanceService.Apply`. |
| `NotificacionesTests.Hex_Valido_DevuelvePincel`, `Apariencia_InfoSurface_UsaAzulClaro`, `Apariencia_AdvertenciaAcento_UsaAmbarOscuro` | 3 | Acceso desde hilo distinto al leer `ActualThemeVariant` en `PincelTema.Resolver`. |
| `FitnessLimpiezaPresentacionTests.Xaml_ControlesInteracivos_TienenNombreAccesible` | 1 | Detector señala controles de contraseña, notificaciones, cobro y atajos, entre otros. Revisar nombres estáticos/dinámicos y capacidad del detector. |
| `FitnessLimpiezaPresentacionTests.Xaml_FontSizeSaleDelTemaYNoDeLiterales` | 1 | Literales señalados en NotificationsTray, CreditoCobranzaView y HomeView. |

Estos son fallos observados en la suite inicial, no diez bugs de negocio demostrados en la aplicación nativa. Primero reproducir y distinguir defecto real, aislamiento/hilo de prueba y limitación del detector; no desactivar pruebas ni añadir excepciones generales para obtener verde. Resolver los relacionados con componentes compartidos en fase 1 y seguir los de crédito en su fase. La suite permanece roja y no cumple la puerta de integración.

- [x] Revisar índice y contratos relevantes de docs, estructura, rutas y antecedentes UI.
- [x] Confirmar herramienta nativa y observar la ventana existente, sin cambios de negocio.
- [x] Crear plan detallado y criterio de aceptación por fase.
- [x] Ejecutar y documentar la suite completa inicial y sus diez fallos.
- [x] Completar fase 0: inventario estático completo, matriz de escenarios y entorno/base efectivos; informe y backlog inicial en QA/fase0.
- [ ] Fases 1–12: ejecución, corrección y aceptación módulo por módulo.

No se fijan plazos antes de conocer los fallos iniciales. El avance se mide por casos y módulos aceptados, no por cantidad de archivos cambiados.

## Evidencia de ejecución — Fase 1

Informe: [QA/fase1/INFORME-FASE-1.md](QA/fase1/INFORME-FASE-1.md). Compilación final: cero advertencias y errores. Suite: 1.060 aprobadas, cero fallos/omitidas; 120 casos transversales identificados en el TRX. Matriz, capturas, snapshots y límites de cobertura en QA/fase1. No confundir el cierre transversal con la aprobación financiera de los módulos.
