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
