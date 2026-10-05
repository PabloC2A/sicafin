# Inventario de tablas — fase 0

Conteo de instancias declaradas en AXAML; StandardTable dentro de CrudTable se cuenta como declaración del componente, no como todas sus instancias en ejecución.

| Archivo | StandardTable | CrudTable | EntityListRow | DataGrid |
|---|---:|---:|---:|---:|
| SICAFIN.Desktop/Controls/Accounting/JournalEntryTable.axaml | 0 | 0 | 0 | 1 |
| SICAFIN.Desktop/Controls/Tables/CrudTable.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Captaciones/Ahorros/AhorroFichaView.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Captaciones/Aportes/AporteFichaView.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Captaciones/Aportes/AporteMantenimientoView.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Configuracion/Cajas/ConfiguracionCajasView.axaml | 0 | 0 | 0 | 1 |
| SICAFIN.Desktop/Views/Configuracion/Catalogos/ConfiguracionCatalogosView.axaml | 1 | 5 | 0 | 0 |
| SICAFIN.Desktop/Views/Configuracion/Productos/ProductosView.axaml | 0 | 3 | 0 | 0 |
| SICAFIN.Desktop/Views/Configuracion/Sucursales/SucursalesView.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Contabilidad/BalanceView.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Contabilidad/LibroDiarioView.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Contabilidad/PlanCuentasView.axaml | 3 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Creditos/CreditoCarteraView.axaml | 2 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Creditos/CreditoFichaView.axaml | 2 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Personal/PersonalView.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Seguridad/UsuariosView.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Socios/SociosListView.axaml | 1 | 0 | 1 | 0 |
| SICAFIN.Desktop/Views/Ventanilla/CajaHistorialView.axaml | 1 | 0 | 0 | 0 |
| SICAFIN.Desktop/Views/Ventanilla/VentanillaView.axaml | 1 | 0 | 0 | 0 |


## Evolución en fase 5

JournalEntryTable deja de usar DataGrid y utiliza StandardTable con ItemsControl y plantillas editables. Conserva Lines, agregar/quitar, numeración y totales del componente. AsientoManualView muestra los totales de su ViewModel y oculta el resumen redundante del componente. El inventario inicial de la fase 0 queda como línea base histórica; esta sustitución corresponde solo al editor contable.


## Evolución en fase 7A

- Ventanilla e historial usan Controls/Caja/MovimientosCajaTable: cinco columnas idénticas, mínimo 900 px, un viewport horizontal para encabezado y filas. Ventanilla conserva paginador de ocho; el historial limita la altura del detalle a 440 px.
- Historial incorpora StandardTable de turnos con mínimo de 860 px y paginación local existente; el detalle se muestra debajo, a todo el ancho.
- Arqueo usa StandardTable para denominaciones: columnas 120, estrella y 150, mínimo 640 px y máximo 380 px de altura. No se requiere desplazamiento horizontal a 780 px.
- El inventario de fase 0 se conserva como línea base histórica.


## Créditos — revisión 7C

CreditoFicha contiene cronograma y transacciones en StandardTable con viewport de 460 px y mínimo de 1040 px, ampliado según sus columnas. CreditoCartera usa tabla paginada de mora (mínimo 920 px) y tabla de cargos (mínimo 720 px, viewport 380 px). Las transacciones incluyen A mora y referencia opcional con recorte y tooltip. Ver VALIDACION-UI-FASE-7C.md.


## Contabilidad — revisión 7D

Balance conserva una StandardTable paginada, mínimo 1120 px. PlanCuentas conserva tres: plan mínimo 1040 px, equivalencias mínimo 1040 px y medios mínimo 560 px. Encabezado y filas comparten columnas y viewport; equivalencias y medios limitan su viewport a 460 px. Plan añade estado activo y equivalencias añade alcance de producto. Ver VALIDACION-UI-FASE-7D.md.


## Administración — revisión 7E

Usuarios usa StandardTable paginada con mínimo de 1040 px; Personal 1100 px y Sucursales 920 px. ConfiguracionCajas reemplaza su DataGrid por StandardTable paginada de cinco columnas, mínimo 980 px, con selección y acción de desactivar vinculada a la entidad de la fila. Productos y Catálogos conservan CrudTable/StandardTable y sus paginadores; StandardTable calcula el ancho mínimo a partir de las columnas. El ListBox de las tablas de riesgo deja de imponer MaxHeight propio. El inventario de fase 0 continúa como línea base histórica. Ver VALIDACION-UI-FASE-7E.md.

## Socios — revisión 7F

Cargos de SocioFicha reemplaza encabezado y listado independientes por StandardTable: mínimo 940 px, viewport máximo 460 px, columnas compartidas y desplazamiento horizontal común. Acciones condicionadas al estado pendiente y consulta válida; nombres completos por tooltip. Ver VALIDACION-UI-FASE-7F.md.
