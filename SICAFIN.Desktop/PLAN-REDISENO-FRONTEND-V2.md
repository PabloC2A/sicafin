# Plan de rediseño frontend V2 — SICAFIN

Estado: fase 0 completada con inventario y galería aislada; las pantallas de producción aún no se han modificado. Alcance: SICAFIN.Desktop. Los documentos de trabajo permanecen locales y no se incluyen en publicaciones a Git.

## Objetivo y dirección visual

Rediseñar los componentes y pantallas indicados por Denis para que las tareas financieras sean claras y la interfaz consistente, legible y profesional. Conservar marca y paleta; usar el azul institucional para acciones principales, turquesa como acento y colores semánticos para estados. Reducir contenedores anidados, alturas innecesarias y acciones duplicadas. Priorizar identidad, importes, contexto y siguiente acción. El buen funcionamiento de la versión anterior no se considera aprobación estética de este rediseño.

Conservar consultas, comandos, DTO, cálculos, autorizaciones, confirmaciones y validaciones financieras. Cambios de selección, foco, filtrado visual y composición de formularios pertenecen al frontend. No agregar datos o acciones que el sistema no soporte.

## Fase 0 — Inventario y propuesta visual

Revisar todas las pantallas solicitadas y sus consumidores compartidos. Guardar referencias del estado actual. Mapear dependencias de wizard, DateField/CalendarDatePicker, modal, filtros, búsqueda y notificaciones. Para fechas, revisar tanto controles envueltos como usos directos. Para modales, revisar Shell, FormDialogShell y diálogos independientes.

Definir escalas de espacio, densidad, tamaños de formularios, acciones principales/secundarias y estructura de una ficha. Preparar una galería de propuestas con datos ficticios: formulario de socio, pasos, fechas y modal de Personal. Proponer pantalla de trabajo, área de resumen y acciones sin repetir títulos.

Iniciar inventario de preparación para oscuro: recursos de colores, contrastes, transparencias, sombras, estados de botones/tablas, ventanas emergentes, calendario, gráficas, logo y pinceles creados en C#.

Cierre: inventario y propuesta inicial verificables; ninguna modificación de contratos o lógica financiera.

## Fase 1 — Wizard y fechas

Wizard: distinguir paso actual, completado y pendiente; retirar conectores sobrantes; nombre del paso y explicación breve. En ancho suficiente, pasos en una línea; en estrecho, mostrar paso actual y progreso compacto en lugar de envolver conectores arbitrariamente. Mostrar siguiente acción junto al contenido; conservar Atrás, Cancelar, validación y confirmación final. No permitir saltos que omitan validaciones. Verificar Registrar socio, consumidor actual de StepperWizard; Solicitud de crédito conserva por ahora sus secciones y se rediseña en fase 5.

Fechas: campo con icono discreto y área pulsable integrada; eliminar apariencia de botón independiente pesado. Mantener escritura manual, apertura del calendario, límites, limpieza de fecha y enlace TwoWay. Usar formato visual consistente dd/MM/yyyy y estados hover/foco/error/deshabilitado. Revisar popup completo, no solo el icono. No convertir fechas de operación en fechas editables si pertenecen al sistema.

Cierre: galería amplia/estrecha; teclado y validación de pasos; fechas nulas, válidas, límites y errores; el consumidor actual y los pilotos de pasos conservan su comportamiento.

## Fase 2 — Modales y selector de socio

Reestructurar el modal compartido: título, descripción y cierre en un único encabezado. Eliminar la franja superior vacía visible en las capturas. Definir anchos por tipo de diálogo: confirmación compacta, formulario medio, búsqueda amplia. El contenido corto no debe crecer hasta ocupar toda la pantalla. Para contenido largo, una sola zona principal de scroll y acciones siempre alcanzables. Formularios en dos columnas solo cuando el ancho real lo permita.

Conservar foco inicial, contención del foco, Escape, cierre permitido por cada flujo, retorno del foco al origen y bloqueo durante guardado. Probar el calendario abierto dentro del modal y los diálogos que no usan FormDialogShell.

Selector de socio: búsqueda enfocada al abrir, resultados con nombre, número, documento y estado; selección de fila clara. Doble clic confirma el socio mediante SeleccionarCommand existente; Enter confirma la fila seleccionada. Mantener una acción visible de seleccionar para quien no use doble clic. Un clic solo destaca la fila. La selección devuelve datos al formulario, sin ejecutar operaciones financieras.

Cierre: modal de Personal y selector como pilotos; luego diálogos de socio, producto, sucursal y confirmación. Tamaños reducidos, errores, listas vacías y carga.

## Fase 3 — Búsquedas y filtros

Inventariar todos los consumidores de FilterBar/SearchBox. En Personal y Sucursales el código ya reacciona al texto, mientras FilterBar muestra Filtrar siempre. Retirar acciones redundantes y definir modos explícitos del componente según comportamiento real.

Filtros locales: aplicar automáticamente al cambiar opción o texto; mantener Limpiar filtros accesible y mostrar criterios activos/resultados. Al cambiar un filtro, regresar a una página válida. Búsquedas que consultan backend: mantener consulta existente, pequeña espera al escribir cuando proceda, cancelación y descarte de respuestas antiguas. Evitar consultar en cada pulsación sin control. Informes con parámetros o consultas costosas deben conservar una acción claramente llamada Consultar cuando sea necesaria, en vez de un Filtrar ambiguo.

Revisar Personal, Sucursales, Productos, Socios, cartera, contabilidad y configuración para detectar botones sin comando útil o acciones duplicadas de lupa/aplicar.

Cierre: cada control visible hace algo verificable; eliminar confirmación innecesaria sin cambiar el alcance de las consultas ni mezclar totales filtrados con totales completos.

## Fase 4 — Registrar socio y ficha

Registro: reorganizar información en bloques con pasos comprensibles, respetando campos y validadores actuales. Separar identificación, datos personales, contacto y revisión mediante la composición de los pasos existentes; una división adicional solo si mejora la tarea. Mostrar campos necesarios antes que opcionales. Ayudas concretas, errores junto al campo y resumen final legible. Mantener lo escrito al retroceder. Explicar el resultado del registro sin inventar estados del backend.

Ficha: encabezado con identidad, número, estado y resumen breve; acción principal contextual y acciones administrativas secundarias agrupadas. Mostrar lo frecuente antes de detalles extensos. Organizar pestañas por información personal, cuentas, cargos e historial sin perder direcciones, familiares e identificadores. Conservar privacidad y condiciones de disponibilidad. Presentar errores de fuentes secundarias sin confundirlos con datos vacíos.

Cierre: ficha con nombres extensos, datos ausentes, varios estados y cuentas/cargos; registro válido/inválido, vuelta entre pasos y revisión sin guardar datos reales.

## Fase 5 — Solicitud, cobro, aprobación y entrega de crédito

Solicitud: socio seleccionado visible y fácil de cambiar; producto y condiciones en orden de lectura; resumen de importe, plazo, tasa y datos ya disponibles en el modelo. No inventar simulaciones o cálculos nuevos. Revisión final antes del comando actual.

Cobro: crédito, titular, saldo y cuota relevantes primero; separar lo adeudado del importe por registrar. Desglose de capital/interés/mora/cargos disponible, medio y referencia próximos a la acción. Excedente y devolución con explicación propia. El resultado registrado debe diferenciarse del formulario previo.

Aprobación y entrega: presentar decisión, aprobación y desembolso según estado actual; separar acciones principales, administrativas y destructivas. Mostrar motivos requeridos en contexto; mantener condiciones de cuatro ojos y autorizaciones. No sugerir una entrega disponible si no cumple el estado existente.

Cierre: revisión de estados solicitado, aprobado, rechazado, activo y cerrado con sustitutos; comandos y reglas intactos.

## Fase 6 — Ahorros y aportaciones

Libreta de ahorros: mantener los elementos que ya funcionan, mejorar jerarquía de titular, número, estado y saldo; movimientos claros, rango consultado y acciones relacionadas. Dar coherencia a vacíos, referencias y fechas.

Depositar/Retirar: misma estructura visual con título y acción diferenciados, cuenta identificada, saldo disponible, importe, medio y referencia. Resumen antes de ejecutar y comprobante claro después. Conservar advertencias y límites existentes.

Certificado de aportaciones: destacar titular, cuenta/certificado, saldo o valor respaldado por datos actuales, compras y movimientos. Reordenar acciones de mantenimiento sin modificar reglas.

Cierre: largos, vacíos, errores, comprobantes y estados de cuenta; no depósitos, retiros ni compras reales durante revisión visual.

## Fase 7 — Conteo y cierre de caja

Organizar como tarea operativa: turno y saldo esperado, conteo por denominación, otros importes disponibles, total contado, diferencia y cierre. Alinear cantidades/importes y dar espacio a la captura repetitiva. Mantener resumen visible cuando el tamaño lo permita, sin tapar contenido en pantallas estrechas. Diferencia siempre acompañada de texto/signo, no solo color.

Separar conteo de confirmación de cierre. Mantener motivo, validaciones y confirmaciones existentes. Fechas de operación claramente identificadas.

Cierre: cuadre, sobrante, faltante, carga y bloqueo; sumas y denominaciones conservadas; ningún cierre real.

## Fase 8 — Administración

Cuentas contables: separar consulta del plan, selección/detalle y edición. Código/nombre, jerarquía, actividad y disponibilidad para movimientos comprensibles. Conservar equivalencias y medios de pago; distinguir sus alcances.

Roles y permisos: rediseño de estructura. Lista de roles y editor/detalle con identidad, estado y acciones claras. Permisos agrupados por módulo con búsqueda; selección legible y cambios pendientes identificables cuando el modelo lo soporte. Acciones de guardar/crear cerca del editor. No otorgar permisos ni modificar autorizaciones para simplificar la UI.

Productos financieros: Nuevo con color institucional y contraste de acción primaria, nunca una acción que se confunda con texto. Pestañas y tablas coherentes para crédito, ahorro y aporte; nombre, tasa/plazo/condiciones y estado solo según datos existentes. Modal específico a cada tipo usando base común.

Configuración general: agrupar catálogos y procesos por tarea; ayudas breves para alcance. Separar configuración habitual de acciones de cierre/procesos. Evitar una pantalla con demasiados botones de la misma importancia.

Cierre: creación/edición/desactivación solo con sustitutos; todos los controles soportan anchos reducidos y nombres largos.

## Fase 9 — Notificaciones y buscador global

Notificaciones: rediseño completo de bandeja, tarjetas y avisos flotantes. Encabezado con cantidad relevante y acciones disponibles; no leído visible sin depender de color. Filas con título, mensaje, contexto/fecha y acceso relacionado cuando existan. Agrupación temporal solo si las fechas están disponibles; distinguir historial de alertas operativas. Ubicar filtros sin dominar la bandeja y mantener marcado de leído/limpieza según comandos existentes. Tamaño adaptable para que popup no salga de la ventana. Estados de carga/error/vacío diseñados.

Buscador global: modal enfocado al campo de búsqueda, resultados agrupados por Socios y Pantallas. Jerarquía título/contexto/identificador, selección por teclado, Enter para abrir y Escape para cerrar. Sugerencias útiles solo a partir de rutas disponibles. Mantener revisión de respuestas concurrentes, errores de consulta y permisos de navegación.

Cierre: búsqueda rápida con respuesta antigua, resultado vacío/error, textos largos, notificaciones múltiples y acciones existentes.

## Fase 10 — Contraseña y login

Crear patrón de campo de contraseña con ojo Mostrar/Ocultar, accesible y utilizable con teclado. Aplicar a nueva contraseña y confirmación; revisar coherencia con contraseña actual y login. Oculta inicialmente, restablecida al salir, sin modificar requisitos, autenticación ni bloqueo de portapapeles existentes. No registrar el texto en capturas o logs.

Login: marca sobria, formulario protagonista, etiquetas legibles, error contextual y acción Entrar clara. Revisar versión estrecha y estado ocupado. Evitar mensajes que revelen más información de autenticación que la que ya devuelve el sistema. No añadir enlaces o flujos que no existan.

Cierre: foco y Enter, mostrar/ocultar sin perder texto, carga, error y restablecimiento de visibilidad.

## Fase 11 — Preparación para oscuro y aceptación final

Comprobar ThemeDictionaries y recursos semánticos por papel: fondo, superficie, texto, borde, selección, foco y estados. App.axaml está fijado en Light; no basta con cambiarlo a Dark. Revisar recursos de Avalonia/Fluent, iconos, calendar popups, modales, gráficas, logo, sombras, notificaciones y convertidores que crean pinceles.

Preparar propuesta de paleta oscura y galería piloto para evaluar compatibilidad. El entregable solicitado es diagnóstico y preparación; no activar automáticamente modo oscuro para el usuario. Implementación completa y persistencia de preferencia se tratan como alcance posterior si se solicitan.

Aceptar cada pantalla a 1440, 1180, 1000 y 780 px de ventana; 560 px para modales/componentes donde sea pertinente. Verificar ancho útil con sidebar expandido/colapsado. Probar escalados reales disponibles y registrar cuáles se usaron. No confundir renderizar una captura ampliada con probar escalado Windows.

Revisar Tab/Shift+Tab/Enter/Escape, foco, textos largos, datos ausentes, contraste, carga, error, doble clic y selección. Compilar y ejecutar pruebas pertinentes sin sumar repeticiones como pruebas distintas. Mantener referencia de los cuatro fallos conocidos de fixtures y distinguirlos de regresiones nuevas.

Cierre: informe de cambios y limitaciones. Publicaciones a Git solo cuando se soliciten, con autor Denis Ruiz, mensaje claro y exclusión de Markdown, src y temporales.

## Método de ejecución

Para cada fase: revisar consumidor/comandos, construir propuesta real en Avalonia con datos ficticios, implementar, comprobar funcionalidad, comparar capturas y registrar resultado. No continuar acumulando componentes con defectos confirmados. Los cambios compartidos se verifican en más de una pantalla antes de extenderlos.

Orden: 0 → 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 → 10 → 11. Cada fase debe producir una mejora visible y un resultado revisable en este mismo chat. No fijar plazos sin conocer el volumen de excepciones de cada componente.

## Registro de avance

- [x] Fase 0: inventario y propuesta visual (DIAGNOSTICO-UI-V2-FASE-0.md).
- [x] Fase 1: wizard y fechas (VALIDACION-UI-FASE-V2-1.md).
- [x] Fase 2: modales y selector de socio (VALIDACION-UI-FASE-V2-2.md).
- [x] Fase 3: búsquedas y filtros (VALIDACION-UI-FASE-V2-3.md).
- [x] Fase 4: registro y ficha del socio (VALIDACION-UI-FASE-V2-4.md).
- [x] Fase 5: solicitud, cobro, aprobación y entrega de créditos (VALIDACION-UI-FASE-V2-5.md).
- [ ] Fases 6–11: pendientes según el orden definido.

## Verificación fase 9 — 04/10/2026

- Bandeja de pendientes rediseñada: orden y agrupación por fecha, estado textual de lectura, filtro automático con validación de rango, reintento y estados carga/error/vacío. Suscripción a cambios de la colección con limpieza al desmontar el control.
- Marcado individual y masivo: retirar únicamente avisos confirmados por Application; conservar los pendientes ante fallo/cancelación. No se añade historial ni se modifica la sucursal usada por la consulta.
- Buscador: accesos rápidos y resultados agrupados, sugerencias según permisos de sesión, foco inicial, flechas/Enter/Escape. Conserva revisión de respuestas antiguas y accesos locales ante fallo de consulta de socios.
- Aviso flotante: ancho máximo y margen lateral, sin ancho fijo de 480 px.
- Compilación y 19 pruebas dirigidas de GlobalSearchViewModel/MainShellViewModel correctas. No se ejecutó la suite completa.
- Renderización fuera de pantalla de controles Avalonia reales con datos ficticios: buscador a 680/360 px; bandeja a 440/336 px. Comprobadas interacciones de teclado, cambios de fechas, rango inválido y actualización de colección. No equivale a navegación en la aplicación nativa ni a probar escala Windows/posición del popup en pantalla.
- Cambios locales; no se publicaron y no se alteraron datos financieros ni autorizaciones reales.

## Verificación fase 10 — 04/10/2026

- PasswordField reutilizable con un único TextBox: máscara inicial, ojo integrado con nombre accesible según acción, texto/selección conservados, portapapeles bloqueado según el patrón existente. Oculta al vaciar el campo y desmontar la vista. Reenvía los errores de validación al input interno.
- Aplicado a login y contraseña actual/nueva/confirmación. Enter envía desde los campos; conserva la acción normal de los botones. Foco inicial en usuario o contraseña actual.
- Login simplificado: marca y formulario, una columna bajo 900 px, márgenes reducidos bajo 480 px. Sin usuario precargado ni enlaces nuevos. Mantiene el comando de autenticación y limpia/oculta contraseña ante resultado fallido o exitoso.
- Mi contraseña: formulario con ayudas breves y medidor orientativo, error del resultado junto a la acción, estado ocupado y bloqueo de entradas durante el envío. Requisitos existentes sin cambios.
- Compilación correcta sin advertencias. 12 pruebas dirigidas de LoginViewModel/ClaveViewModel correctas; no se ejecutó la suite completa.
- Controles Avalonia reales renderizados fuera de pantalla con sustitutos: login a 1440/1000/780/360 px; Mi contraseña a 1100/520/360 px. Revisados estados vacío/carga/error y validación. Comprobados Tab/Shift+Tab/Espacio en el ojo, Enter, foco inicial, máscara, selección y bloqueo de portapapeles. Capturas únicamente con campos vacíos o claves ficticias enmascaradas.
- No equivale a iniciar sesión en la aplicación nativa ni a probar escala Windows. Cambios locales, sin publicación y sin modificar credenciales reales ni backend.

## Verificación fase 11 — 04/10/2026

Preparación Light/Dark implementada y revisión dirigida documentada en VALIDACION-UI-FASE-V2-11.md. Modo claro permanece activo. Corregida flecha corrupta del historial; tildes verificadas en capturas de la ficha. 36 pruebas dirigidas correctas. La aceptación nativa completa y el calendario oscuro siguen pendientes; no se declara listo para activar Dark en todas las pantallas.

## Ampliación solicitada: apariencia habilitada y regresión de login — 04/10/2026

Implementadas opciones Claro/Oscuro/Sistema en el menú del perfil, con persistencia local. Corregido fallo StaticResource de KpiCard que cerraba la aplicación al entrar al tablero. Ver VALIDACION-UI-APARIENCIA-Y-LOGIN.md para comprobaciones y límites de validación nativa.
