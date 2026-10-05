# Sistema visual SICAFIN — fase 1

Fecha: 3 de octubre de 2026. Base implementada; aplicación por pantalla y corrección de tablas siguen en las fases siguientes.

## Identidad y jerarquía

- Azul de marca: #1B4965. Acción principal y texto destacado.
- Turquesa de marca: #5DC1B9. Acentos de identidad; no usar como fondo dominante de todos los estados.
- Blanco para superficies y #F4F7FA para página/superficies secundarias.
- Texto principal #123042 y secundario #5E7480.
- Los estados siempre incluyen texto. Los badges usan superficies suaves y texto oscuro para evitar competir con los datos.
- Hover de acción principal #163E56; presión #123042.
- SelectionSurfaceColor reserva una superficie diferenciada para la corrección de tablas en fase 2.

## Recursos y geometría

| Recurso | Valor / aplicación |
|---|---|
| AppFontFamily | Inter; familia principal existente |
| CodeFontFamily | Consolas, Cascadia Mono, Courier New; códigos y valores que ya usaban monoespaciado |
| PageTitleFontSize | 28 |
| SectionTitleFontSize | 20 |
| CardTitleFontSize | 16 |
| BodyTextFontSize | 14 |
| DenseTextFontSize | 13 |
| CaptionTextFontSize / TableHeaderFontSize | 12 |
| ControlMinHeight | 42; altura mínima compartida de campos y botones estándar |
| CompactActionSize | 32; acciones de fila |
| ControlPadding | 14,8 |
| ActionPadding | 16,8 |
| CardPadding | 20; conserva densidad existente de tarjetas |
| BadgePadding | 10,4 |
| BadgeCornerRadius | 12 |
| Small / Medium / LargeCornerRadius | 6 / 10 / 14; recursos existentes |
| EntityRowMinHeight | 56; lista con nombre y metadatos |
| TableRowMinHeight / TableCellPadding | 44 / 16,10; aplicados a filas y encabezados en fase 2 |

Mantener la escala Space4/8/12/16/24/32 como preferida. Space2/20/40 se conservan para compatibilidad con consumidores existentes. No sustituir valores locales de vistas de forma indiscriminada: pueden expresar una variante compacta, un editor o una necesidad de navegación.

La altura mínima no garantiza altura exacta: contenido, estilos locales y templates pueden aumentar el tamaño. La fase 2 unificó padding y columnas de tablas; ver VALIDACION-UI-FASE-2.md para contrato de desplazamiento y comprobaciones.

## Estados de controles

- Inputs conservan foco, error, solo lectura y deshabilitado; padding y altura ahora comparten recursos.
- FocusBorderColor usa azul oscuro. Se conserva el adorno de foco Fluent. Los templates y SystemAccentColor también influyen en el color final del foco; comprobar en cada control al aplicar las siguientes fases.
- Botones principales tienen colores de hover y presión propios.
- Botones principales, secundarios e iconos tienen selector focus-visible, sin cambiar geometría al enfocar.
- Los badges activos/aprobados usan azul sobre turquesa suave; pendientes marrón sobre amarillo suave; rechazo/error rojo oscuro sobre rosa suave; éxito verde oscuro sobre verde suave; cierre/inactividad texto secundario sobre fondo neutro.
- No se alteran las reglas que deciden estado, permisos, disponibilidad de comandos ni balance del asiento. La contradicción de balance se corregirá en su fase específica.

## Comprobaciones realizadas

- Compilación Desktop correcta: 0 advertencias y 0 errores. Se usó salida temporal porque la aplicación existente permanecía abierta.
- Revisión visual en una ventana temporal que carga Themes/Theme.axaml y StatusBadge reales de Desktop, sin arrancar Bootstrapper ni conectarse a una base.
- Observados título, texto auxiliar, acción principal/secundaria/deshabilitada, campo de texto, foco, cinco estados y tarjeta.
- La galería confirmó que las superficies semánticas y textos se renderizan, y que el campo muestra un contorno visible al enfocar.
- No se reinició la sesión del usuario ni se realizaron operaciones financieras.
- La revisión de los pilotos con los nuevos estilos, del escalado y de todas las excepciones locales continúa en las fases de aplicación. No se afirma una validación completa de accesibilidad.

### Contrastes calculados de recursos

Relación de luminancia sRGB; cálculo de pares opacos declarados, no medición de todos los píxeles renderizados.

| Combinación | Relación |
|---|---:|
| Texto principal / blanco | 13,75:1 |
| Texto secundario / fondo página | 4,56:1 |
| Activo / superficie suave | 8,62:1 |
| Pendiente / superficie suave | 6,84:1 |
| Error / superficie suave | 6,01:1 |
| Éxito / superficie suave | 5,69:1 |
| FocusBorderColor / InputSurfaceColor | 9,41:1 |
| Texto blanco / acción principal | 9,60:1 |

Las combinaciones de texto comprobadas superan 4,5:1. Transparencias, controles deshabilitados, colores de templates y overrides locales requieren evaluación específica; no quedan cubiertos por esta tabla.

## Archivos modificados

Themes/Spacing.axaml, Colors.axaml, Typography.axaml, Buttons.axaml, Inputs.axaml, Cards.axaml, EntityList.axaml y Badges.axaml. Se conserva Theme.axaml y su estructura de inclusión. Sin cambios de dependencias, backend, bindings o lógica financiera.

## Siguiente entrega

Fase 2 realizada: contrato de geometría de StandardTable, alineación de Diario/Socios, selección persistente y desplazamiento. Siguiente entrega: fase 3, pulido específico de Movimientos contables.


## Patrón de Socios — fase 4

- Nombre principal y fecha de ingreso como metadato; ciudad se mantiene en su propia columna.
- Avatar de 32 px con iniciales en azul sobre superficie suave, para acompañar al nombre.
- Selección con fondo y marca vertical, más el nombre y número en el área de Ver ficha. El hover conserva un tono más suave.
- Datos opcionales ausentes o en blanco se representan con una raya. Textos recortados conservan su valor completo en tooltip.
- Búsqueda y estado tienen etiquetas y una única acción Aplicar filtros. Restablecer limpia ambos.
- Los resultados identifican filtros aplicados. Editar los controles muestra Cambios sin aplicar; pasar de página conserva los filtros cargados.
- Los encabezados ordenan únicamente la página actual; no comunicar un orden global que el contrato del servidor no permite solicitar.
- Paginador: debajo de 760 px de ancho propio, contador y botones ocupan líneas separadas.


## Patrón de edición contable — fase 5

- Campos editables visibles desde el inicio; código a la izquierda e importes a la derecha. El nombre de cuenta es de solo lectura y se consulta mediante ListarPlanCuentas existente.
- JournalEntryTable usa StandardTable con plantillas de fila y campos TextBox; reemplaza el DataGrid de edición de este componente. Código, debe, haber y quitar línea forman un recorrido explícito de Tab y Shift+Tab.
- Cada importe conserva texto y decimal por separado: un texto inválido se muestra con error, limpia el decimal anterior y bloquea el guardado. No redondear silenciosamente importes con más de dos decimales.
- Mostrar formato de ejemplo según CultureInfo.CurrentCulture y rechazar agrupaciones ambiguas de miles.
- Una sola fuente de totales en la pantalla, AsientoManualViewModel. Igualdad de importes no equivale a disponibilidad de Guardar: distinguir partidas incompletas, importes por revisar, datos generales pendientes y listo para guardar.
- Cero de diferencia tiene color neutro; una diferencia se acompaña de aviso y estado de revisión. No mostrar una confirmación verde para dos totales vacíos.
- Errores de formato junto al campo; falta de código o debe y haber simultáneos junto a la línea; resumen antes de Guardar.
- El backend conserva la validación definitiva de cuentas, período y publicación. La consulta de nombres no demuestra que la cuenta esté activa o admita partidas.


## Formularios y diálogos comunes — fase 6

- Mantener una etiqueta visible por campo. El placeholder aporta un ejemplo; no sustituye la etiqueta.
- DateField y AmountInput: usar `IsRequired="True"` para requisitos existentes y `HelpText` para instrucciones breves. IsRequired no valida por sí mismo.
- Usar `field-help` para ayuda y el mecanismo DataValidationErrors para errores junto al campo. Actualizar el mensaje cuando cambia el error.
- FormDialogShell separa contenido desplazable y acciones, observa comandos asíncronos y admite ErrorMessage/BusyMessage. Aceptar debe describir la acción; reservar danger para acciones destructivas y conservar Cancelar secundario.
- La capa modal limita la altura y contiene Tab. Foco inicial en el primer editor; confirmaciones en Cancelar. Conservar el comando de cierre y el foco de origen.
- Mostrar estados inicial, carga, ausencia de coincidencias y fallo con textos distintos. Un error de consulta no equivale a una lista vacía.
- EmptyState requiere ActionText y ActionCommand para mostrar una acción. Mantener nombre accesible y tooltip en botones con icono.
- Selector de socios usa StandardTable y permite desplazamiento horizontal; no comprimir columnas hasta ocultar valores financieros o identidades.


## Ventanilla y Caja — fase 7A

- Separar saldo autoritativo, fondo inicial y totales de movimientos. Los totales del turno no deben depender de la página visible.
- Usar MovimientosCajaTable para fecha completa, tipo, monto, efecto firmado y descripción; conservar ancho mínimo y tooltip del texto recortado.
- No presentar un fallo de consulta como turno cerrado. Conservar los datos previos con aviso y bloquear edición hasta actualizar.
- Sin conteo físico, diferencia pendiente con raya. Mostrar explicación de faltante/sobrante además del color.
- Copiar denominaciones solo actualiza el conteo local. El cierre conserva una confirmación explícita con los importes.
- Identificar el turno seleccionado y limpiar su detalle cuando deja de estar en la página/filtro. Distinguir equipo pendiente del equipo de la consulta cargada.


## Captaciones — fase 7B

AccountHeaderCard separa las acciones del titular y la información de cuenta. Los historiales de ahorro y aportes usan StandardTable con mínimo de 950 px y altura máxima de 460 px; el scroll lo controla la tabla. Los datos opcionales usan raya, las cantidades se alinean a la derecha y el estado sin movimientos pertenece a la cuenta consultada. Ver VALIDACION-UI-FASE-7B.md para comprobaciones y límites.


## Créditos — fase 7C

Saldo de capital, próxima cuota y vencimiento se muestran antes de las pestañas. Cronograma y transacciones comparten columnas entre encabezado y filas, con importes a la derecha; A mora forma parte del historial. Los formularios distinguen importes por registrar de operaciones registradas y mantienen las acciones según el estado del crédito. FilterBar usa un único contenedor de filtros al reorganizarse bajo 880 px, evitando duplicar un control visual. Ver VALIDACION-UI-FASE-7C.md.


## Contabilidad — fase 7D

Identificar el período aplicado al balance y bloquear exportación cuando el selector cambia o falla la consulta. Mostrar cuadre únicamente con datos. Separar estado activo de capacidad de recibir movimientos en cuentas; mostrar alcance de equivalencias por producto. Los fallos conservan datos con aviso y bloquean la edición del catálogo afectado. Separar acciones mensuales del cierre por sucursal y su fecha. Ver VALIDACION-UI-FASE-7D.md.


## Administración y configuración — fase 7E

En listas de administración, conservar ejes compartidos y tooltip para texto recortado. Alinear tasas, importes y cantidades a la derecha también en el encabezado. Separar creación de un perfil de consulta de perfiles; colocar Crear rol después de los permisos. Mostrar el selector de rol junto a la cuenta seleccionada. Distinguir bloqueo de actividad y avisos de consulta de validación del formulario. Los diálogos usan el estado ocupado del padre. Las acciones por fila reciben su entidad como parámetro cuando corresponda, conservando la confirmación existente. Ver VALIDACION-UI-FASE-7E.md.

## Socios y navegación — fase 7F

Ficha en dos columnas con textos ajustados y privacidad restablecida al cambiar de socio. Separar errores de identidad, cuentas y cargos; bloquear acciones sobre datos cuya consulta falló. Pasos del asistente y acciones se ajustan de línea. Header mantiene acciones de sesión visibles y desplaza módulos. Portadas pasan a una columna bajo 680 px; Inicio apila gráficos bajo 1000 px. Mostrar el alcance temporal real de cada indicador. Ver VALIDACION-UI-FASE-7F.md.

## Reportes y comprobantes — fase 7G

Agrupar parámetros y formatos por reporte; explicar el alcance independiente de cada filtro. Dos columnas de formatos pasan a una bajo 680 px. Ajustar textos largos en tarjetas y comprobantes; colocar el código en una fila propia. Mostrar errores locales y bloquear filtros/descargas durante generación. Mantener comandos y generadores existentes. Ver VALIDACION-UI-FASE-7G.md.

## Revisión final — fase 8

Usar tokens de tipografía y nombres accesibles en los controles interactivos. Botones de éxito usan SuccessDarkColor para texto blanco legible. Los modelos de filas editables comparten validación sin participar en navegación. Operaciones de búsqueda reemplazables mantienen el estado ocupado de la consulta vigente. Ver VALIDACION-UI-FASE-8.md para evidencia y límites de aceptación.
