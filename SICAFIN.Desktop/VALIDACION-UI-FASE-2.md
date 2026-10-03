# Fase 2 — Tablas consistentes

Fecha: 3 de octubre de 2026. Estado: implementación y comprobación de componentes terminadas.

## Cambios

- StandardTable usa un viewport compartido para encabezado y filas. Las listas paginadas desplazan verticalmente con la página; una tabla con altura limitada utiliza ese mismo viewport para desplazamiento vertical. En ese caso el encabezado se desplaza con las filas, no queda fijo.
- La tabla calcula un ancho mínimo a partir de las columnas declaradas: ancho fijo, reserva de 220 para flexibles, 120 para Auto, separación y padding. ContentMinWidth permite configurar la base de presentación.
- ContentWidth fija un ancho finito a la grilla interior, usando el viewport disponible. Un texto largo ya no aumenta por sí solo las columnas flexibles al medirse dentro del scroll horizontal.
- Encabezados y filas normales consumen TableCellPadding (16,10). Se eliminaron márgenes horizontales duplicados de todos los encabezados StandardTable/CrudTable en vistas.
- Socios elimina la columna vacía inicial del encabezado y utiliza la misma distribución que EntityListRow. Se centra el estado y se agrega tooltip al nombre completo.
- ListBox de tablas no introduce desplazamiento adicional, padding ni margen de ítem. Los fondos transparentes de filas permiten mostrar la selección del ContentPresenter.
- Selección persistente con SelectionSurfaceColor; hover separado. Las filas mantienen separadores y altura mínima común.
- Encabezados ordenables usan altura compacta para no heredar el tamaño de botones de formulario.
- Aportes: la columna de acción deja de ser Auto, con un ancho compartido de 110. La altura limitada pasa al contenedor de tabla, conservando acceso por scroll a la lista de excedentes.
- PaginationControl distingue la página activa y conserva el indicador durante hover. IPaginable expone CurrentPage; Socios y PaginadorLista notifican ese estado. La lógica y comandos de paginación no cambian.
- Diario muestra tooltip para el detalle recortado.

## Comprobaciones

1. Compilación Desktop correcta, sin errores ni advertencias, usando salida aislada para conservar la sesión abierta del usuario.
2. 97 pruebas existentes superadas: VistasXamlSmokeTests, SociosEntityListTests y LibroDiarioViewModelTests. Después del último ajuste se ejecutó de nuevo ese conjunto y pasó.
3. Comparación estructural de los grids de encabezado/fila en todas las tablas StandardTable/CrudTable de vistas: sin diferencias de ColumnDefinitions ni ColumnSpacing entre los pares comparables. Socios se revisó también con su fila compuesta.
4. Galería temporal sin Bootstrapper ni conexión a datos: StandardTable, EntityListRow, PaginationControl y estilos reales de Desktop con registros ficticios.
5. Tabla amplia de 1140: las siete posiciones horizontales del encabezado y primera fila coinciden exactamente en la medición de layout.
6. Tabla estrecha de 780: aparece scroll horizontal; las siete posiciones siguen coincidiendo.
7. Después del scroll horizontal: las posiciones de ambos cambian por el mismo desplazamiento y siguen coincidiendo.
8. Altura limitada a 240: aparece barra vertical y se conserva la igualdad horizontal de columnas.
9. Clic en fila y clic fuera: el fondo seleccionado permanece visible.
10. Cambio a página 2: rango pasa a 9–16 de 24 y el botón 2 queda destacado al retirar el puntero.
11. Textos largos se recortan dentro de su columna; tooltip permite consultar el texto completo en los casos modificados.
12. Tabla vacía: conserva encabezado sin generar filas ficticias ni errores.

Las métricas anteriores corresponden a la galería aislada, no a una medición de todas las vistas con datos reales. Las capturas se observaron en la conversación; no se añadieron archivos de imagen al repositorio.

## Alcance y pendientes

Cambios limitados a SICAFIN.Desktop, sin modificación de contratos Application, persistencia ni reglas financieras. No se guardaron ni anularon operaciones. La ventana de SICAFIN que ya estaba abierta conserva el ensamblado anterior hasta reiniciar.

Los cambios compartidos se aplican a Socios, Diario, Ventanilla, Historial de caja, Contabilidad, Créditos, Captaciones, Personal, Usuarios, Sucursales, Productos y Catálogos. El pulido específico de cada pantalla se mantiene en sus fases.

El DataGrid editable del asiento y el de configuración de cajas conservan su mecanismo nativo; la revisión específica de celdas/edición sigue en fase 5 y la del módulo de configuración. No se cambió la contradicción de balance del asiento en esta fase.

No se afirma que se ejecutó la suite completa. Antes de commit/integración se aplicará la política de pruebas completa documentada. No se realizó commit ni publicación.
