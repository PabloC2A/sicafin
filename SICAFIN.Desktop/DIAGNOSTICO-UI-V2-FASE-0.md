# Rediseño frontend V2 — Fase 0

Fecha: 3 de octubre de 2026. Fase completada: inventario, dirección visual y propuesta aislada en Avalonia. No se modificaron pantallas, controles, ViewModels ni temas de producción.

## Hallazgos confirmados

1. MainShellView reserva una fila superior de modal con fondo diferente y botón de cierre; los formularios aportan un segundo encabezado. Esa composición explica la franja vacía visible en las capturas del usuario.
2. StepperWizard permite envolver los pasos en WrapPanel y mantiene conectores dentro de cada elemento. Al reducir ancho, la secuencia visual puede partirse. Registrar socio es su único consumidor declarado en Views; Solicitud de crédito sigue siendo un formulario por secciones.
3. Las fechas usan CalendarDatePicker tanto directamente como dentro de DateField. Inputs estiliza el contenedor, pero la apariencia del botón del calendario sigue perteneciendo a su plantilla. Hay que abordar ambos caminos y las fechas internas de notificaciones.
4. FilterBar muestra siempre una acción Filtrar y además SearchBox contiene su búsqueda. Personal y Sucursales notifican cambios al escribir; hay redundancia comprobada en esas listas. Los otros consumidores se revisarán individualmente para no confundir filtros locales y consultas al servidor.
5. SocioSelectorDialogView dispone de SeleccionarCommand y un botón por fila; no hay un enlace declarado de doble clic. El rediseño puede aprovechar ese comando para doble clic y Enter sin añadir operaciones de negocio.
6. App.axaml fija RequestedThemeVariant en Light. Colors contiene la paleta clara; gran parte de las vistas usa recursos dinámicos, pero GeometriaLinea crea colores y blanco en C#, DonutChart recibe ColorHex y PincelTema tiene colores de respaldo. NotificacionCard resuelve recursos sin variante explícita. Estas rutas deben revisarse antes de implementar oscuro.

## Mapa de pantallas solicitado

| Área | Implementación principal | Fase V2 |
|---|---|---|
| Pasos | Controls/Wizard/StepperWizard | 1 |
| Fechas | Controls/Forms/DateField, Themes/Inputs y usos directos | 1 |
| Modales | Shell/MainShellView, Controls/Dialogs/FormDialogShell y diálogos independientes | 2 |
| Buscar socio | Views/Dialogs/SocioSelectorDialogView | 2 |
| Filtros | Controls/Layout/FilterBar, Forms/SearchBox y consumidores | 3 |
| Registro y ficha de socio | Views/Socios/SocioRegistroView y SocioFichaView | 4 |
| Solicitud, cobro, aprobación y entrega | Views/Creditos/CreditoSolicitudView, CreditoCobranzaView, CreditoAprobacionView | 5 |
| Ahorros, depósitos y retiros | Views/Captaciones/Ahorros/AhorroFichaView y AhorroOperacionView | 6 |
| Certificados de aportaciones | Views/Captaciones/Aportes/AporteFichaView y AporteCompraView | 6 |
| Conteo y cierre | Views/Ventanilla/CajaArqueoView | 7 |
| Cuentas contables | Views/Contabilidad/PlanCuentasView | 8 |
| Roles y permisos | Views/Seguridad/RolesView | 8 |
| Productos | Views/Configuracion/Productos/ProductosView y ProductoDialogView | 8 |
| Configuración general | Views/Configuracion/Catalogos/ConfiguracionCatalogosView | 8 |
| Notificaciones | Controls/Notifications/NotificationsTray, NotificacionCard y aviso flotante de MainShell | 9 |
| Búsqueda global | Views/Dialogs/GlobalSearchView | 9 |
| Mi contraseña y login | Views/Seguridad/ClaveView y LoginView | 10 |
| Preparación para oscuro | App, Themes, navegación, gráficas y popups | 11 |

## Reglas propuestas

- Marca y paleta actuales: azul #1B4965 para acciones principales; turquesa #5DC1B9 como acento. Fondo suave #F4F7FA, superficies blancas y texto #123042; estos valores se convertirán en recursos semánticos durante implementación.
- Texto de tarea principal 28 px; sección 20 px; contenido 14 px; etiquetas 13 px y ayudas 12 px. Conservar legibilidad al reducir el ancho, sin compensar con texto cada vez más pequeño.
- Campos y acciones principales: mínimo 44 px. Espacio de grupos 24 px, entre campos 18–20 px y entre etiqueta/campo 6–8 px. Ritmo basado en escala compartida; variantes de densidad para tablas se decidirán por tarea.
- Formulario: dos columnas cuando haya ancho útil suficiente y una cuando los campos se estrechen. El prototipo se verificó a 1180/780; no certifica todavía la variante de una columna ni escalados de Windows.
- Modal de formulario medio: aproximadamente 640 px de ancho con contenido natural. Encabezado integrado con título, descripción y cierre; pie con Cancelar y acción principal. El contenido largo tiene scroll; no se añade una franja superior exclusiva para la X.
- Paso actual, completado y pendiente con texto y forma, además de color. En el piloto, bajo 950 px de ventana se presenta paso actual + progreso compacto. El umbral definitivo dependerá del ancho del componente, no del ancho total de la aplicación.
- Una acción principal por bloque de tarea; acciones auxiliares visualmente secundarias; acciones destructivas separadas y con confirmaciones existentes.
- Estados de carga, error, vacío y datos presentes deben tener composición propia. Un error de consulta no representa una lista vacía. Los campos conservarán validaciones reales e información al volver entre pasos.

## Propuesta construida

Proyecto aislado: C:/Users/DENIS/AppData/Local/Temp/sicafin-v2-fase0/Propuesta.csproj. Usa Avalonia, el tema actual y los assets de marca reales; los datos y la interacción son de demostración. No crea mediador, servicios de negocio, sesión ni conexión a base de datos.

Registro propuesto: tres pasos actuales, composición de dos columnas, área auxiliar de proceso en ancho amplio y versión compacta en estrecho. Vista de contacto, revisión final y acciones dentro del formulario. La revisión recuerda el estado inicial Pendiente sin atribuir al prototipo la capacidad de aprobar o registrar.

Modal propuesto: Personal con ocho campos, opción de oficial, encabezado integrado y acciones próximas al contenido. Campo de fecha con icono Material discreto y apertura del calendario nativo. El icono se superpone en el piloto para evaluar el aspecto; en fase 1 se implementará la solución estable en la plantilla/componente, conservando entrada manual y accesibilidad.

Capturas en C:/Users/DENIS/AppData/Local/Temp/sicafin-v2-fase0:
- registro-amplio.png: 1180×900.
- registro-estrecho.png, registro-contacto.png y registro-revision.png: 780×900.
- modal-amplio.png: 1180×900.
- modal-estrecho.png: 780×760.

Para abrir el prototipo interactivo: dotnet C:/Users/DENIS/AppData/Local/Temp/sicafin-v2-fase0/build/Propuesta.dll. Sus botones no envían datos al backend. La validación demostrativa de identidad comprueba solo que los campos no estén vacíos; no reemplaza la validación de cédula ni los validadores del sistema.

## Comprobaciones y límites

La compilación de la galería y su referencia Desktop completó con cero errores y cero advertencias. Cuatro comprobaciones del prototipo correctas: bloquear avance con identidad vacía, avanzar al contacto, conservar valores de texto al volver y abrir calendario nativo en el modal. Se inspeccionaron capturas amplias/estrechas del registro y modal. Registro completo de demostración: qa.txt en la carpeta de la propuesta.

La fase 0 no altera la versión estable publicada ni certifica formularios conectados. No se creó personal ni socios reales. No se cambió el tema de la aplicación ni se habilitó oscuro. Quedan para implementación: validador real del wizard, plantilla de fecha definitiva, fechas límite, limpieza, foco, teclado completo, selector con doble clic y aplicación a todos los consumidores.

Las cuatro incidencias de fixtures de pruebas conocidas permanecen como referencia de la validación anterior; no son comprobaciones fallidas de esta propuesta visual.

Siguiente: fase 1 — Wizard y fechas, tomando esta galería como referencia visual y respetando la API de los componentes actuales.
## Dependencias de componentes

| Componente | Vistas | Instancias declaradas |
|---|---:|---:|
| wizard | 1 | 1 |
| fechas_directas | 2 | 4 |
| fechas_componente | 9 | 15 |
| formularios_modales | 5 | 5 |
| filtros | 8 | 8 |
| campos_password | 3 | 5 |

Conteos de declaraciones en Views; no incluyen controles internos ni instancias creadas por código. Solicitud de crédito no utiliza StepperWizard actualmente.

### wizard

- SICAFIN.Desktop/Views/Socios/SocioRegistroView.axaml: 1.

### fechas_directas

- SICAFIN.Desktop/Views/Home/HomeView.axaml: 2.
- SICAFIN.Desktop/Views/Reportes/ReportesView.axaml: 2.

### fechas_componente

- SICAFIN.Desktop/Views/Configuracion/Catalogos/CatalogoDialogView.axaml: 2.
- SICAFIN.Desktop/Views/Contabilidad/AsientoManualView.axaml: 1.
- SICAFIN.Desktop/Views/Contabilidad/LibroDiarioView.axaml: 2.
- SICAFIN.Desktop/Views/Contabilidad/PeriodoContableView.axaml: 1.
- SICAFIN.Desktop/Views/Creditos/CreditoCarteraView.axaml: 2.
- SICAFIN.Desktop/Views/Personal/PersonalDialogView.axaml: 1.
- SICAFIN.Desktop/Views/Socios/SocioDialogView.axaml: 4.
- SICAFIN.Desktop/Views/Socios/SocioEditarView.axaml: 1.
- SICAFIN.Desktop/Views/Socios/SocioRegistroView.axaml: 1.

### formularios_modales

- SICAFIN.Desktop/Views/Configuracion/Catalogos/CatalogoDialogView.axaml: 1.
- SICAFIN.Desktop/Views/Configuracion/Productos/ProductoDialogView.axaml: 1.
- SICAFIN.Desktop/Views/Configuracion/Sucursales/SucursalDialogView.axaml: 1.
- SICAFIN.Desktop/Views/Personal/PersonalDialogView.axaml: 1.
- SICAFIN.Desktop/Views/Socios/SocioDialogView.axaml: 1.

### filtros

- SICAFIN.Desktop/Views/Configuracion/Cajas/ConfiguracionCajasView.axaml: 1.
- SICAFIN.Desktop/Views/Configuracion/Catalogos/ConfiguracionCatalogosView.axaml: 1.
- SICAFIN.Desktop/Views/Configuracion/Productos/ProductosView.axaml: 1.
- SICAFIN.Desktop/Views/Configuracion/Sucursales/SucursalesView.axaml: 1.
- SICAFIN.Desktop/Views/Contabilidad/PlanCuentasView.axaml: 1.
- SICAFIN.Desktop/Views/Creditos/CreditoCarteraView.axaml: 1.
- SICAFIN.Desktop/Views/Personal/PersonalView.axaml: 1.
- SICAFIN.Desktop/Views/Seguridad/UsuariosView.axaml: 1.

### campos_password

- SICAFIN.Desktop/Views/Seguridad/ClaveView.axaml: 3.
- SICAFIN.Desktop/Views/Seguridad/LoginView.axaml: 1.
- SICAFIN.Desktop/Views/Seguridad/UsuariosView.axaml: 1.

