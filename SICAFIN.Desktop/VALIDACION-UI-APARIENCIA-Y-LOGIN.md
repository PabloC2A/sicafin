# Apariencia y corrección de cierre al iniciar sesión

04/10/2026. Cambios locales solicitados tras la fase 11; no publicados.

## Incidencia y corrección

El registro sicafin-20261004.log muestra un fallo fatal al construir HomeView tras autenticar: KpiCard.axaml buscaba SecondaryColor con StaticResource dentro de TargetNullValue. Al mover la paleta a ThemeDictionaries el recurso estático no estaba disponible durante esa construcción. Se sustituyó por un estilo con DynamicResource y una binding que devuelve UnsetValue para conservar el estilo cuando Acento es nulo.

El piloto anterior de la fase 11 no incluía la transición login -> HomeView. Esta omisión permitió la regresión. Ahora se prueba RootNavigator real, scopes, LoginViewModel, MainShellViewModel, ViewLocator, HomeView y logout, con autenticación y consultas ficticias. La construcción y el layout del inicio pasan en ambos temas.

## Apariencia

- Menú de perfil: Cambiar contraseña, Apariencia, Cerrar sesión.
- Modal con Claro, Oscuro y Según el sistema. RadioButtons aplican el tema al seleccionar; Listo, X y Escape cierran. No hay botón de cancelar porque el cambio es inmediato.
- Preferencia local en AppData/Roaming/Sicafin/appearance.json. El servicio singleton se carga antes de la primera ventana; se conserva al salir/entrar y al reiniciar. Según el sistema usa ThemeVariant.Default de Avalonia.
- Configuración ausente/dañada: claro como valor inicial. Si no puede guardarse, el tema se aplica y aparece una advertencia en el modal. No se modifica la base de datos.
- Se desacopló la X del encabezado y el botón Cancelar del pie de FormDialogShell para permitir un diálogo con cierre y una única acción final.

## Tema global

- Paletas Light/Dark con las mismas 127 claves. Colores de marca/acciones separados de colores para texto.
- Calendario, campos, placeholders, expander, filas seleccionadas, paginación, avatares, wizard y contador de avisos ajustados para contraste oscuro.
- Pinceles programáticos de notificaciones, KPI y gráficas actualizan al cambiar el tema; colores semánticos de los segmentos y leyendas siguen la variante. SetCurrentValue conserva las bindings cuando se repinta la tendencia/leyenda.
- No quedan StaticResource para colores ni resoluciones TryGetResource con variante nula en los consumidores revisados.

## Verificación realizada

- dotnet build SICAFIN.Desktop --no-restore: 0 errores y 0 advertencias, salida normal actualizada para el próximo arranque.
- 42 pruebas dirigidas correctas: AppearanceTests, LoginViewModelTests, MainShellViewModelTests, NotificacionesTests y HomeTableroTests. No se ejecutó la suite completa.
- RootNavigator y vistas reales: login exitoso -> tablero, menú del perfil enlazado, selección de tema con Espacio, cambio inmediato, cierre con Escape, logout. Con sustitutos de autenticación, no credenciales reales.
- 87 UserControls/vistas con constructor sin argumentos construidos y medidos en Light y Dark: 174 instancias, no 174 pruebas de negocio. Esta comprobación detecta errores de construcción/layout; no certifica todos los estados con datos.
- Capturas con datos ficticios: inicio y modal de apariencia a 1440 px; ficha del socio a 1180; login/contraseña a 1000 y 360; roles, cuentas, productos y configuración a 1100/520; arqueo de caja a 1100/520; buscador a 680/360; notificaciones a 440/336 con estados vacío/carga/error.
- Buscador probado con flechas/Enter/Escape; avisos con filtro automático por fecha y cambios de colección. Tendencia KPI comprobada al cambiar tema y posteriormente al cambiar los datos.
- Fuente UTF-8 revisada sin marcadores comunes de corrupción. git diff --check correcto.

## Límites

Las capturas son renderizado Avalonia headless fuera de pantalla. No equivalen a validar posición de popups, escalado de Windows, cambio real de la configuración de color de Windows ni ejecutar operaciones financieras con datos reales. Estas comprobaciones nativas siguen pendientes. La preferencia de apariencia real del usuario no fue alterada por los pilotos: estos guardan archivos en directorios temporales.
