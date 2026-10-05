# Plan de remodelación UX/UI de SICAFIN Desktop

Fecha: 3 de octubre de 2026.
Estado: fases 0, 1, 2, 3, 4 y 5 completadas. Tablas compiladas, pruebas existentes superadas y componentes observados en galería aislada; revisión por pantalla continúa en las fases siguientes.

## Objetivo y alcance

Crear una interfaz financiera clara, consistente y cómoda para trabajar durante varias horas: localizar información, comparar importes y completar operaciones con menos dudas. Mantener la identidad de SICAFIN y mejorar la experiencia mediante componentes compartidos.

La implementación se concentra en SICAFIN.Desktop: Themes, Controls, Views, Shell y, cuando sea necesario, lógica de presentación de sus ViewModels. Conservar contratos, DTO, comandos funcionales y reglas de negocio existentes. No modificar Application, Domain o Infrastructure como parte de la remodelación. Desktop actualmente referencia tanto Application como Infrastructure; esta iniciativa no cambia esa arquitectura.

La autorización del usuario cubre la ejecución de la remodelación del frontend. Las decisiones visuales rutinarias se resolverán durante el trabajo sin pedir confirmaciones repetidas. No realizar operaciones financieras reales para validar la interfaz; utilizar estados locales o datos de prueba confirmados. No publicar, desplegar ni enviar cambios a terceros como parte de este plan.

## Principios de diseño

1. Dar prioridad a la lectura de datos y a las tareas frecuentes.
2. Mantener logo y colores de marca: azul #1B4965 y turquesa #5DC1B9.
3. Usar color semántico junto con texto para estados, errores y resultados.
4. Compartir geometría entre encabezados y celdas; evitar ajustes independientes a ojo.
5. Mantener una jerarquía evidente: página, sección, datos, ayudas.
6. Usar Mifos y src como referencias de patrones; no trasladar CSS directamente a Avalonia ni copiar una interfaz completa.
7. Cambiar componentes existentes antes de introducir variantes nuevas.
8. Separar cambios visuales de cambios funcionales para facilitar revisión y recuperación.

## Pautas incorporadas de docs

Revisión realizada el 3 de octubre de 2026. Los documentos aportan restricciones arquitectónicas y de ingeniería, no un sistema visual completo. Se contrastarán sus ejemplos y cifras con el código actual antes de aplicarlos.

- Mantener MVVM, compiled bindings y x:DataType donde corresponda. Code-behind solo para comportamiento de interfaz: sin negocio ni acceso a persistencia.
- Conservar inyección por constructor, factoría de ViewModels y scopes de sesión. No introducir Service Locator ni otro contenedor al remodelar navegación.
- Presentar resultados y errores a través de los mecanismos existentes, conservando validación y permisos del backend.
- Mantener decimal para importes; el formato visual no modifica cálculo ni redondeo financiero.
- Conservar asincronía y propagación de CancellationToken en operaciones existentes.
- Utilizar Socio en textos de interfaz aunque los contratos técnicos usen Cliente.
- Tratar Fineract como referencia conceptual del negocio; Mifos/src como referencia visual independiente.
- Mantener compilación sin advertencias. Antes de un commit o integración, verificar que pasa la suite completa según la política documentada; durante los cambios ejecutar las comprobaciones pertinentes.
- Development y Production pueden compartir la ruta predeterminada de base local. Usar una ruta aislada confirmada antes de probar guardados; no asumir aislamiento por el nombre del entorno.
- Las fases históricas de startup descritas en docs son distintas de las fases de esta remodelación UX/UI.

Referencias: docs/01-arquitectura/02-responsabilidades-por-capa.md; docs/01-arquitectura/01-principios-y-patrones.md; docs/01-arquitectura/04-contrato-startup-y-ciclo-vida.md; docs/03-estandares-de-codigo/04-manejo-resultados-y-errores.md; docs/03-estandares-de-codigo/06-estrategia-pruebas.md; docs/03-estandares-de-codigo/07-lenguaje-ubicuo-y-git.md; docs/02-plataforma-y-lenguaje/04-asincronia-y-rendimiento.md; docs/06-entornos-y-configuracion.md.

## Fase 0 — Línea base y diagnóstico

### Tareas
- Revisar instrucciones del repositorio y cambios locales antes de editar. Preservar archivos ajenos a la tarea.
- Compilar Desktop y registrar fallos previos para distinguirlos de regresiones.
- Iniciar en Development: dotnet run --project SICAFIN.Desktop -- --environment Development.
- Confirmar cómo se conecta el entorno y qué datos pueden usarse para validación.
- Inventariar vistas y controles: StandardTable, EntityListRow, CrudTable, JournalEntryTable y DataGrid nativo.
- Revisar Themes/Theme.axaml y App.axaml, incluido el orden de inclusión del tema DataGrid. Verificar precedencia antes de cambiarla.
- Registrar padding, margin, anchos, alineación y barras de desplazamiento de cada tipo de tabla.
- Documentar estados de carga, vacío, error, seleccionado y deshabilitado.
- Registrar capturas comparables de las tres pantallas piloto y dimensiones de ventana.
- Crear una lista de problemas con prioridad: lectura/edición bloqueada, inconsistencias de interacción y pulido visual.

### Hallazgos iniciales que requieren comprobación
- LibroDiarioView repite columnas en encabezado y filas, pero el encabezado añade Margin="16,0" al padding de StandardTable.
- SociosListView añade una columna inicial de 16 y márgenes que no coinciden con la geometría de EntityListRow.
- StandardTable aloja encabezado y filas en contenedores de desplazamiento diferentes; comprobar el ancho efectivo con scrollbar vertical.
- JournalEntryTable necesita revisar visibilidad de editores, contenido de celdas y estilos del DataGrid.
- La captura de asiento muestra diferencia cero roja y badge Balanceado: revisar coherencia visual sin redefinir las reglas contables.

### Entregable y cierre
Inventario y diagnóstico con causas verificadas. Compilación inicial registrada. Si la ejecución queda bloqueada por entorno, documentar la limitación y continuar con las tareas independientes; no declarar validación visual realizada.

## Fase 1 — Sistema visual compartido

### Archivos principales
Themes/Colors.axaml, Typography.axaml, Spacing.axaml, Cards.axaml, Buttons.axaml, Inputs.axaml, Badges.axaml, Icons.axaml y Theme.axaml.

### Tareas
- Consolidar recursos existentes y eliminar duplicaciones solamente cuando se comprueben sus usos.
- Definir roles de color: acción principal, acento, texto, borde, fondo, hover, selección, foco y estados semánticos.
- Definir tipografía para título, sección, cuerpo, dato auxiliar y encabezado de tabla; conservar una familia principal.
- Evaluar dígitos de ancho uniforme para importes; reservar monoespaciado para códigos cuando mejore su lectura.
- Usar una escala de espacios 4/8/12/16/24/32 y pocas variantes de radios.
- Establecer alturas iniciales: controles de 40 px, filas simples de 44–48 px y filas enriquecidas de 56–64 px, ajustables tras validación.
- Reducir bordes y sombras redundantes; reservar las superficies para agrupar contenido relacionado.
- Definir foco de teclado visible y selección distinguible del hover.
- Medir contraste de texto y controles; ajustar colores derivados manteniendo los colores de marca.

### Entregable y cierre
Guía de recursos y estilos aplicados a los pilotos. Los tamaños son decisiones iniciales, no garantías antes de ver el resultado. Ningún cambio global deja controles ilegibles o sin foco visible.

## Fase 2 — Reparar y consolidar tablas

### Archivos principales
Controls/StandardTable.axaml y su código asociado; Controls/Tables/EntityListRow.axaml, CrudTable.axaml; Themes/DataGrid.axaml y EntityList.axaml; vistas consumidoras.

### Tareas
- Definir quién aporta el padding horizontal: componente o consumidor, evitando duplicarlo.
- Establecer un contrato de columnas consistente para encabezado y cuerpo. Elegir la solución compatible con los controles existentes después de revisar sus consumidores.
- Corregir primero las tablas de LibroDiarioView y SociosListView.
- Mantener el mismo ancho disponible cuando aparece desplazamiento vertical.
- Sincronizar desplazamiento horizontal y comprobar el comportamiento en ventana estrecha.
- Definir anchos mínimos y evitar que columnas flexibles oculten información esencial.
- Alinear texto y códigos a la izquierda, importes a la derecha y estados/acciones de forma uniforme.
- Revisar encabezados ordenables, indicador de dirección y área de clic.
- Garantizar selección visible, incluso cuando un Border interior pinta su propio fondo.
- Mostrar contenido largo con recorte controlado y acceso al valor completo donde sea necesario.
- Unificar altura de fila, separadores y paginación; hacer evidente la página activa.
- Revisar todas las vistas consumidoras antes de dar por terminado un cambio compartido.

### Matriz de comprobación
Lista vacía; una fila; página completa; nombres y descripciones largos; datos ausentes; selección; ordenamiento; cambio de página; barra vertical visible; desplazamiento horizontal; ventana reducida.

### Entregable y cierre
Encabezados y valores comienzan o terminan en el mismo eje según su alineación. No hay columnas solapadas ni diferencias de ancho por scroll. Se conservan selección, doble clic, comandos y paginación.

## Fase 3 — Piloto de consulta: Movimientos contables

### Archivos principales
Views/Contabilidad/LibroDiarioView.axaml; Controls/Layout/PageHeader.axaml y FilterBar.axaml; Controls/PaginationControl.axaml.

### Tareas
- Ordenar la página en título/acción, período, búsqueda/filtros, resultados y paginación.
- Reducir superficies anidadas sin perder la separación funcional.
- Alinear fechas y botón Consultar y revisar adaptación al ancho disponible.
- Integrar la tabla corregida y enfatizar lectura de debe/haber.
- Dar contexto a los totales: confirmar si representan período, resultado filtrado o página antes de cambiar etiquetas.
- Mostrar filtros activos y acción de limpieza de forma comprensible.
- Corregir icono de Exportar PDF conservando el comando.
- Revisar carga, error, ausencia de movimientos y consulta sin coincidencias.

### Entregable y cierre
Pantalla de referencia para consultas financieras. El período consultado y el alcance de los totales son comprensibles; búsqueda, filtros y exportación mantienen su funcionamiento.

## Fase 4 — Piloto de entidades: Socios

### Archivos principales
Views/Socios/SociosListView.axaml; EntityListRow; estilos de listas y badges.

### Tareas
- Aplicar columnas y padding unificados.
- Mantener nombre como dato principal y fecha/ciudad como metadatos secundarios.
- Ajustar avatar para que no desplace ni compita con el nombre.
- Revisar textos largos, documento, número de socio y datos ausentes.
- Unificar presentación de estados existentes sin alterar su significado.
- Hacer evidente la fila seleccionada y disponibilidad de Ver ficha.
- Comprobar ordenamiento, búsqueda, filtro de estado y doble clic.

### Entregable y cierre
Patrón reutilizable para listas de entidades. Todos los encabezados coinciden con sus columnas y el socio seleccionado es reconocible.

## Fase 5 — Piloto de edición: Registro contable manual

### Archivos principales
Views/Contabilidad/AsientoManualView.axaml; Controls/Accounting/JournalEntryTable.axaml y código asociado; controles de fechas e importes.

### Tareas
- Revisar bindings y plantillas de las celdas antes de atribuir campos vacíos únicamente al estilo.
- Hacer visibles las zonas editables y el estado de edición activa.
- Alinear código, cuenta, debe, haber y eliminación de línea.
- Establecer presentación monetaria consistente compatible con la edición y cultura existentes.
- Ordenar los campos generales y explicar requisitos mediante etiquetas/ayudas.
- Revisar foco y navegación Tab entre celdas, campos y acciones.
- Mostrar errores junto a su origen y un resumen cuando corresponda.
- Coordinar color de diferencia y estado de balance usando validación existente. Distinguir igualdad de totales de posibilidad de guardar.
- Revisar tamaños y disposición de totales en ventana reducida.
- Cambiar icono de Volver al diario y clarificar jerarquía de acciones.
- Verificar agregar/quitar línea y actualización de totales con datos de prueba; evitar guardar operaciones reales.

### Entregable y cierre
El usuario identifica dónde escribir, qué falta y qué acción puede realizar. El aspecto visual no comunica un asiento válido si la validación actual lo considera incompleto.

## Fase 6 — Formularios, diálogos y estados comunes

Estado: completada el 3 de octubre de 2026. Evidencia y límites en [VALIDACION-UI-FASE-6.md](VALIDACION-UI-FASE-6.md).

### Archivos principales
Themes/Inputs.axaml, Buttons.axaml, Dialogs.axaml y Badges.axaml; Controls/Forms; Controls/Dialogs; Controls/Primitives; Views/Dialogs.

### Tareas
- Normalizar etiquetas, campos requeridos, ayudas y errores.
- Evitar que el placeholder sustituya la etiqueta.
- Distinguir controles editables, solo lectura y deshabilitados.
- Mantener acciones principales, secundarias y destructivas consistentes.
- Evitar iconos genéricos de suma en acciones de volver, exportar o consultar.
- Revisar dimensiones y desplazamiento de diálogos largos.
- Comprobar foco inicial, recorrido de teclado y cierre según comportamiento existente.
- Unificar estados de carga, vacío y error, con mensajes específicos de la tarea.
- Evitar clics repetidos durante operaciones mediante estados de presentación existentes.
- Revisar nombres accesibles de controles con icono y herramientas emergentes.

### Entregable y cierre
Los mismos controles se ven y se comportan igual en distintas vistas. Los errores indican qué ocurrió y qué puede hacer el usuario.

## Fase 7 — Aplicación por módulos

Cada módulo sigue el ciclo: inventario específico → aplicación de patrones → ajuste de excepciones → compilación y verificación → capturas y registro.

### 7A. Ventanilla y Caja

Estado: completada el 3 de octubre de 2026. Evidencia y límites en [VALIDACION-UI-FASE-7A.md](VALIDACION-UI-FASE-7A.md).
- VentanillaView, CajaAperturaView, CajaArqueoView y CajaHistorialView.
- Priorizar lectura de movimientos, entrada/salida, saldo, totales y estado del turno.
- Corregir la tabla de movimientos mostrada en las capturas.
- Verificar visualmente estados de caja existentes y acciones disponibles sin operar una caja real.

### 7B. Captaciones
- AhorroApertura, AhorroOperacion, AhorroMantenimiento y AhorroFicha.
- AporteApertura, AporteCompra, AporteMantenimiento y AporteFicha.
- Unificar encabezado de cuenta, selección de socio, saldo, historial, formularios y recibos.
- Dar claridad a monto, cuenta destino y resultado de operación según la información existente.

### 7C. Créditos
- CreditoCartera, CreditoSolicitud, CreditoAprobacion, CreditoFicha y CreditoCobranza.
- Priorizar saldos, cuotas, vencimientos y estados.
- Revisar pasos del formulario, tablas y acciones por estado.
- Evitar ocultar datos de riesgo ya disponibles mediante recortes o baja jerarquía visual.

### 7D. Contabilidad restante
- PlanCuentas, PeriodoContable y Balance.
- Unificar jerarquía de cuentas, filtros, importes, totales y acciones existentes.
- Revisar datos extensos y lectura de agrupaciones.

### 7E. Administración y configuración

Estado: completada el 3 de octubre de 2026. Evidencia y límites en [VALIDACION-UI-FASE-7E.md](VALIDACION-UI-FASE-7E.md).
- Usuarios, Roles, Personal, Sucursales, Productos, Catalogos y ConfiguracionCajas.
- Aplicar patrón de listas y diálogos CRUD.
- Revisar permisos y disponibilidad visual de acciones sin modificar autorizaciones.

### 7F. Fichas de socios y navegación
- SocioRegistro, SocioEditar, SocioFicha, selectores y diálogos relacionados.
- Shell/MainShellView, Sidebar, Header, Home y dashboards de módulos.
- Unificar ubicación actual, breadcrumbs, títulos, pestañas y acciones.
- Mantener datos frecuentes al alcance y reducir decoración que compita con la tarea.
- Corregir navegación que conserva scroll de otra pantalla y revisar header con acciones recortadas en ventana restaurada, hallazgos confirmados en fase 0.

### 7G. Reportes y documentos visibles
- ReportesView, tarjetas de descarga y ReciboOperacion.
- Clarificar filtros, alcance, formatos y acciones disponibles.
- Verificar que el rediseño no altera los comandos de generación/exportación.

### Entregable y cierre
Todos los módulos inventariados siguen los patrones comunes. Las excepciones justificadas quedan documentadas y no crean estilos duplicados innecesarios.

## Fase 8 — Verificación final y limpieza

### Tareas
- Compilar Desktop y ejecutar las comprobaciones funcionales pertinentes a cambios de lógica de presentación.
- Revisar visualmente cada patrón y las vistas afectadas por estilos globales.
- Validar tamaños amplios y reducidos; comprobar escalados de Windows disponibles y registrar los realmente probados.
- Revisar contraste, foco, teclado, textos extensos y datos ausentes.
- Comprobar formatos de moneda, fechas y decimales con la configuración existente.
- Revisar búsquedas, filtros, ordenamiento, selección y paginación de los pilotos.
- Eliminar estilos sin uso solo tras comprobar referencias.
- Revisar el diff para detectar cambios ajenos al frontend o modificaciones accidentales de lógica financiera.
- Actualizar guía visual, capturas y lista de limitaciones pendientes.

### Entregable y cierre
Informe breve de cambios y comprobaciones, guía de componentes y limitaciones explícitas. No declarar la aplicación libre de errores ni flujos probados si no se verificaron.

## Gestión de entregas

| Entrega | Fases | Evidencia |
|---|---|---|
| Base | 0–1 | Diagnóstico, compilación inicial y reglas visuales |
| Consulta | 2–3 | Tablas corregidas y Movimientos contables |
| Entidades | 4 | Socios y patrón de lista |
| Edición | 5 | Registro contable manual y patrón editable |
| Componentes | 6 | Formularios, diálogos y estados |
| Módulos | 7A–7G | Revisión por módulo y capturas |
| Cierre | 8 | Verificación final y documentación |

No asignar fechas antes de conocer los bloqueos y el volumen de excepciones. Registrar el avance real por fase. Las correcciones de componentes compartidos requieren revisión de sus consumidores antes de continuar.

## Fuera del alcance inicial

- Reescribir arquitectura o cambiar contratos de backend.
- Nuevas reglas financieras, permisos o funcionalidades de negocio.
- Migrar framework o actualizar dependencias sin una necesidad demostrada.
- Crear tema oscuro, cambiar marca o sustituir logo.
- Copiar completamente Mifos o incorporar su aplicación dentro de Desktop.
- Despliegues, publicación y operaciones financieras reales.

## Registro de avance

- [x] Plan detallado creado.
- [x] Fase 0: línea base, diagnóstico y revisión visual en vivo de los tres pilotos (ver DIAGNOSTICO-UI-FASE-0.md).
- [x] Fase 1: sistema visual compartido (ver GUIA-VISUAL-UI.md; revisión inicial en galería aislada).
- [x] Fase 2: tablas (ver VALIDACION-UI-FASE-2.md).
- [x] Fase 3: movimientos contables (ver VALIDACION-UI-FASE-3.md).
- [x] Fase 4: socios (ver VALIDACION-UI-FASE-4.md).
- [x] Fase 5: asiento manual (ver VALIDACION-UI-FASE-5.md).
- [x] Fase 6: controles comunes.
- [x] Fase 7A: caja (ver VALIDACION-UI-FASE-7A.md).
- [x] Fase 7B: captaciones (ver VALIDACION-UI-FASE-7B.md; integración y límites registrados).
- [x] Fase 7C: créditos (ver VALIDACION-UI-FASE-7C.md; incidencias generales registradas para 7F/8).
- [x] Fase 7D: contabilidad restante (ver VALIDACION-UI-FASE-7D.md).
- [x] Fase 7E: administración (ver VALIDACION-UI-FASE-7E.md).
- [x] Fase 7F: socios y navegación (ver VALIDACION-UI-FASE-7F.md; cuatro incidencias anteriores de pruebas pendientes para fase 8).
- [x] Fase 7G: reportes y comprobantes visibles (ver VALIDACION-UI-FASE-7G.md).
- [x] Fase 8: revisión frontend y limpieza (ver VALIDACION-UI-FASE-8.md; 475/479 pruebas Desktop correctas, cuatro fixtures pendientes en SICAFIN.Tests e integración real por validar).
