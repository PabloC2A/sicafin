# Diagnóstico UX/UI — fase 0

Fecha: 3 de octubre de 2026.
Estado: fase 0 completada, incluyendo revisión visual en vivo de los tres pilotos. Pruebas exhaustivas de estados y tamaños quedan para sus fases de implementación.

## Línea base verificada

- SDK disponible: .NET 10.0.401.
- `dotnet build SICAFIN.Desktop --no-restore`: correcto, 0 errores y 0 advertencias.
- Inicio: `dotnet run --project SICAFIN.Desktop --no-build -- --environment Development`.
- Arranque Development completó inicialización de dependencias y verificación de identidad; Windows expuso una ventana titulada SICAFIN del ejecutable compilado.
- El arranque utiliza la base local de AppData/Roaming/Sicafin y ejecuta su preparación/migraciones habituales. Development no implica por sí solo una base aislada de prueba. No se realizaron operaciones financieras, ediciones de registros ni autenticación automatizada.
- En el primer intento la herramienta rechazó la captura con `Computer Use was not approved to use desktop`. El acceso funcionó posteriormente; el usuario inició sesión manualmente y se revisaron las tres pantallas piloto. Ver revisión complementaria al final.
- No se encontraron AGENTS.md en la búsqueda del repositorio ni en el directorio Desktop superior. No se modificó el contenido local de .github, que ya estaba sin seguimiento.
- Esta fase agrega documentación; no cambia estilos, vistas, bindings ni backend.

## Inventario

### Revisión complementaria de docs

Se revisaron el índice, responsabilidades por capa, principios y patrones, consumo de resultados/errores, estrategia de pruebas, glosario, asincronía, entornos y referencias Fineract. También se localizaron las restricciones relevantes de startup. Se incorporaron al plan las reglas de MVVM, bindings tipados, inyección y scopes, decimal, cancelación y terminología Socio. No se identificó una guía visual completa en los documentos revisados.

La documentación confirma que Development y Production pueden usar la misma ruta predeterminada de base local. Sus cifras de pruebas, versiones y ejemplos se consideran descriptivos y se verificarán contra el código vigente. Los enlaces absolutos antiguos apuntan al equipo de otro colaborador; para esta tarea se leyeron los archivos locales. No se modificaron esos enlaces ni el contenido de docs.

Se encontraron 52 vistas AXAML y 30 controles AXAML. Las declaraciones de tablas incluyen 19 StandardTable (una dentro de CrudTable), 8 CrudTable, una EntityListRow y dos DataGrid nativos. Los conteos corresponden a declaraciones, no a filas ni instancias en ejecución.

El detalle por archivo está en INVENTARIO-TABLAS-UI.md.

| Componente | Responsabilidad actual | Impacto de una corrección |
|---|---|---|
| StandardTable | Superficie, encabezado, desplazamiento y contenido de filas | Socios, Caja, Contabilidad, Créditos, Captaciones y Administración |
| CrudTable | Acción de creación y envoltura de StandardTable | Productos y Catálogos |
| EntityListRow | Avatar, nombre/metadatos, columnas y estado | Padrón de socios |
| JournalEntryTable | DataGrid editable, líneas y resumen de totales | Asiento manual |
| DataGrid de configuración de cajas | Lista y acciones por caja | Configuración de cajas |
| PaginationControl | Rango mostrado y botones de página | Todas sus vistas consumidoras |

## Hallazgos prioritarios

### P1 — Diferente geometría entre encabezados y filas

**Confirmado en código y coherente con las capturas del usuario.**

StandardTable aplica `table-header` con padding horizontal de 12. LibroDiarioView añade margen horizontal de 16 al Grid del encabezado: origen efectivo de 28 antes de otros detalles de plantilla. Las filas `data-row` tienen padding horizontal de 14. Es una diferencia estructural de 14 unidades lógicas entre ambos contenedores; no una medición del desplazamiento final en pantalla.

En Socios, el encabezado combina padding de 12, margen de 16, columna inicial de 16 y columna de avatar de 44. La fila tiene padding de 16 y columna de avatar de 44. Además, el encabezado y la fila distribuyen diferente espacio disponible a la columna flexible del nombre.

**Acción:** definir una única responsabilidad para padding y una geometría equivalente de columnas. Revisar todos los consumidores antes de cambiar StandardTable.

### P1 — Estado de balance contradictorio

**Confirmado en código.** JournalEntryTable considera balanceado cualquier caso donde debe == haber, incluido 0 == 0. AsientoManualViewModel exige total debe positivo, diferencia cero y al menos dos partidas válidas. El resumen del control puede mostrar éxito mientras la página considera incompleto el asiento. El control pinta Difference siempre con ErrorColor.

**Acción:** presentar por separado incompleto, balanceado y descuadrado, coordinando la presentación con la validación existente. No relajar la condición que permite guardar.

### P1 — Edición del asiento poco evidente

**Observado en capturas; causa completa pendiente.** Las filas presentan códigos pero no zonas editables claras en cuenta/debe/haber. El código utiliza DataGridTextColumn editable y no permite concluir solo por la imagen si las celdas están vacías, en reposo o afectadas por estilos/bindings.

**Acción:** comprobar bindings y modo de edición en vivo, después mejorar affordance, alineación monetaria y foco. No atribuirlo todavía a un fallo de backend.

### P2 — Selección puede quedar cubierta por el fondo de la fila

**Riesgo identificado en código; pendiente de verificación visual.** ListBoxItem seleccionado recibe un fondo, pero Border.data-row y Border.entity-list-row pintan su propio fondo opaco. Hover y selección también pueden confundirse.

**Acción:** hacer que la presentación interior refleje el estado seleccionado y distinguirlo de hover sin perder legibilidad.

### P2 — Distribución y desplazamiento se calculan por separado

**Estructura confirmada; impacto pendiente de prueba.** StandardTable contiene scroll horizontal exterior y scroll vertical interior solo para filas; sus consumidores contienen ListBox con desplazamiento propio. No hay contrato de columnas compartidas ni ancho mínimo del contenido en StandardTable.

**Acción:** probar scrollbar vertical, ventana reducida y contenido largo. Decidir el dueño del desplazamiento y del ancho disponible antes de sumar más ScrollViewer.

### P2 — Página activa sin tratamiento específico

**Confirmado en AXAML.** Los botones numéricos de PaginationControl comparten estilo transparente y no vinculan su apariencia a CurrentPage en el control inspeccionado.

**Acción:** indicador de página activa visible y accesible, conservando los comandos.

### P2 — Totales del diario sin alcance explícito

**Confirmado en ViewModel.** TotalDebe y TotalHaber suman la colección Diario completa del período consultado. La búsqueda filtra DisplayedItems; no esos totales. El PDF también utiliza Diario completo.

**Acción:** indicar que son totales del período y que la exportación corresponde al período. No cambiar su cálculo como si fuera un ajuste de estilo.

### P2 — Estados de carga/vacío no uniformes entre pilotos

**Confirmado a nivel de las vistas inspeccionadas.** Socios declara skeleton y EmptyState. LibroDiario no declara estados equivalentes dentro de la vista. Puede existir una presentación global de busy/error: verificar Shell antes de añadir indicadores duplicados.

**Acción:** definir dónde se muestra cada estado y distinguir período sin datos de búsqueda sin coincidencias.

### P3 — Iconos genéricos de acciones

**Confirmado.** PageHeader ya expone PrimaryIconKind, cuyo valor por defecto es Plus. Diario y AsientoManual no especifican otro valor, por eso exportar y volver muestran suma.

**Acción:** asignar iconos por vista usando la propiedad existente; no crear otro componente.

### P3 — Bordes y densidad visual

**Observado en capturas.** Diario acumula tarjeta, barra de filtros y superficie de tabla. El formulario del asiento y otras vistas presentan radios/espacios que deben normalizarse. Ya existen recursos Space y radios de 6/10/14; consolidar antes de añadir otros.

**Acción:** jerarquía de superficies más sencilla conservando agrupaciones útiles.

## Estilos y precedencia

App.axaml incluye FluentTheme, después Themes/Theme.axaml y después el tema Fluent de DataGrid. Themes ya centraliza colores, tipografía, espacios, botones, inputs, tablas, tarjetas y badges. El orden de DataGrid requiere comprobación; no se ha demostrado que sea la causa de las celdas o encabezados.

Inputs ya contempla foco, error, deshabilitado y solo lectura. Los campos usan MinHeight 42. La fase 1 debe partir de estos recursos y documentar excepciones necesarias, en lugar de reemplazarlos indiscriminadamente por 40.

## Evidencia visual disponible

Las seis capturas aportadas por el usuario muestran padrón de socios, movimientos del turno, diario y asiento manual. Se usan como evidencia previa, sin afirmar dimensiones de ventana, DPI o comportamiento interactivo que no se pueden inferir de los recortes.

Se observaron nuevas capturas en la conversación mediante Computer Use. No se guardaron archivos de imagen adicionales. Las observaciones y dimensiones reportadas quedan registradas en la revisión complementaria.

## Orden de intervención recomendado

1. Consolidar recursos de geometría y estados en fase 1.
2. Reparar StandardTable y sus consumidores, empezando por Diario y Socios.
3. Verificar selección, ancho reducido, scrollbar y paginación.
4. Pulir Diario con totales del período e iconos correctos.
5. Pulir Socios y estados de lista.
6. Revisar editor del asiento y coordinar sus estados con el ViewModel.

## Comprobaciones pendientes

- Estados vacío, carga y error en ejecución; selección de Socios y edición activa del asiento ya observadas.
- Textos largos, ventana reducida y escalado de Windows.
- Medición de contraste con colores efectivos del render.
- Confirmar un entorno/dataset aislado antes de guardar operaciones de prueba.

La revisión inicial permite comenzar la fase 1. Estas comprobaciones pendientes forman parte de la validación posterior a las correcciones; no impiden cerrar el diagnóstico inicial.

## Revisión visual complementaria — acceso habilitado

El usuario autorizó la observación y realizó el inicio de sesión manualmente. Se navegó por Socios, Movimientos contables y Registro contable manual. No se introdujeron valores ni se guardaron, eliminaron, anularon o exportaron operaciones.

Se observaron capturas de ventana de 1282 × 751 y, al maximizar, 1536 × 816, según las dimensiones de las imágenes retornadas. Son tamaños de captura; no se midió DPI ni se cambió el escalado de Windows.

| Comprobación | Resultado observado |
|---|---|
| Socios: encabezados frente a contenido | Desalineamiento visible, especialmente nombre y columnas de identificación |
| Socios: clic en primera fila y clic fuera | Fondo cambia con hover; al salir desaparece el resaltado. Falta un indicador persistente de selección. No se infiere solo por esto que el binding de selección haya fallado |
| Diario: desplazamiento vertical | Permite alcanzar tabla completa, paginación y bloque de anulación |
| Diario: página 2 | Registros cambian; rango pasa de 1–8 a 9–16 de 306. No hay distinción visual clara del número activo |
| Diario: columnas | Encabezados y valores presentan desplazamientos coherentes con los márgenes detectados |
| Asiento: importe en reposo | Celda vacía sin indicación de que admite entrada |
| Asiento: doble clic en Debe | Aparece TextBox y foco; Escape abandona edición sin introducir datos. Se descarta que la celda sea simplemente no editable |
| Asiento: balance inicial | Totales cero, diferencia roja, badge verde Balanceado y botón Guardar deshabilitado. Contradicción visual confirmada |
| Asiento: ventana maximizada | Formulario se expande y conserva columnas; la fila seleccionada usa turquesa intenso. No se concluye contraste suficiente sin medir |
| Navegación diario → asiento | Se conserva desplazamiento previo y la nueva página abre con título/resumen fuera de vista; subir devuelve el encabezado |
| Barra superior en ventana restaurada | Parte derecha de navegación/acciones queda fuera del área visible; al maximizar aparecen búsqueda, notificaciones y cuenta |

### Hallazgos adicionales para el plan

- P2: comprobar y corregir restauración del scroll al cambiar de pantalla, manteniendo una política explícita de regreso a listas.
- P2: revisar adaptación del header al ancho disponible. La ventana restaurada oculta acciones de su extremo derecho.
- P2: el editor del asiento tiene selección muy intensa, mientras las listas no tienen selección persistente evidente; unificar tratamiento visual por contexto.

### Cierre de fase 0

Compilación, arranque, inventario, documentación arquitectónica y observación de pilotos realizados. Causas estructurales identificadas y prioridades registradas. Los escenarios de vacío/error, pruebas completas de teclado, scroll horizontal y contraste medido se comprobarán al implementar cada componente.
