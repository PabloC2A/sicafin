# Gráficos y Visualización Financiera (`Avalonia.Controls.Charts`)

Referencia de [Avalonia.Controls.Charts](https://docs.avaloniaui.net/api/avalonia/controls/charts) (paquete [`Avalonia.Controls.Charts`](https://docs.avaloniaui.net/api/packages/avalonia-controls-charts)) orientada a tableros gerenciales, cartera, liquidez, morosidad y seguimiento de indicadores en **SICAFIN**.

> **Nota de gobernanza (`Directory.Packages.props` / `DEC-88`)**: `Avalonia.Controls.Charts` es un paquete oficial de *Avalonia Accelerate* (licencia comercial) y **no** está preinstalado en `Directory.Packages.props` por defecto. Antes de agregarlo a un proyecto de SICAFIN, confirmar licencia y registrarlo en `docs/LICENCIAS_TERCEROS.md` y `Directory.Packages.props`.
> **Regla financiera SICAFIN**: los cálculos y persistencia siguen en `long` (centavos/unidades enteras exactas); la conversión a `double` para graficar se hace únicamente al proyectar puntos de visualización en el ViewModel.

---

## 1. Arquitectura Base, Ejes, Leyendas y Accesibilidad

- **Jerarquía de controles**:
  - `ChartBase` (`Title`, `Legend`, `Palette`, `DataPointClicked`, `DataPointHovered`, `ExportCompleted`, `ExportFailed`).
  - Bases especializadas: `CartesianChart`, `ComboChart`, `FinancialChart`, `ItemsChartBase`, `AxisChartBase`, `AxisGridChartBase`, `AxisGridPlotAreaChartBase`, `SelectableChartBase`, `HighlightableChartBase`.
  - Contratos: `ISeriesChart`, `ISelectableChart`, `IIndexSelectableChart`, `IItemSelectableChart`, `IHighlightableChart`, `IAxisBrushChart`, `IGridLineBrushChart`, `IPlotAreaBackgroundChart`.
- **Ejes (`ChartAxis`)**:
  - `CategoryAxis` (`CategoryPlotMode`), `NumericalAxis` (`ScaleBreak` para saltar rangos atípicos), `DateTimeAxis` (`DateTimeUnit`), `LogarithmicAxis`.
  - Posicionamiento y etiquetas: `ChartAxisPosition`, `YAxisPosition` (eje primario, secundario o múltiples ejes Y con nombre en `ComboChart`), `LabelFitMode` (evita solapamiento de etiquetas).
- **Leyendas y Paletas accesibles**:
  - `ChartLegend` (`LegendPosition`, `LegendAlignment`, `LegendMarkerShape`, `ChartLegendItem`, `LegendItemClicked`).
  - `ChartPalette`, `DefaultPalette` y **`ChartPatternPalette`** (`PatternStyle`): combina colores con tramas visuales para accesibilidad de usuarios con daltonismo o impresión monocromática.

---

## 2. Catálogo de Gráficos por Caso de Uso en SICAFIN

### 2.1. KPIs, Metas e Indicadores de Gestión (SEPS / JPRF / Gerencia)
- **`KpiCard`** (`KpiDeltaType`): tarjeta de métrica única con *sparkline* y variación porcentual/absoluta.
- **`SparklineChart`** (`SparklineType`): tendencia compacta en línea (ideal dentro de filas o tarjetas).
- **`BulletChart`**: métrica real frente a objetivo con bandas cualitativas (ej. cobertura de liquidez o meta de colocación).
- **`GaugeChart`**, **`CircularGaugeChart`**, **`LinearGaugeChart`** (`LinearGaugeRange`), **`ProgressDonutChart`**, **`SemiDonutChart`**, **`LiquidFillGauge`**, **`WaffleChart`**: avance porcentual y umbrales de cumplimiento.

### 2.2. Evolución de Cartera, Captaciones y Flujo de Caja
- **`CartesianChart`** y **`ComboChart`** (combina barras + líneas con múltiples ejes Y).
- **Series cartesianas (`CartesianSeries`)**: `BarSeries`, `StackedBarSeries`, `Stacked100PercentBarSeries`, `LineSeries`, `SplineSeries`, `StepLineSeries` (`StepLineMode`), `AreaSeries`, `SplineAreaSeries`, `StackedAreaSeries`, `AreaRangeSeries`, `RangeBarSeries`, `LollipopSeries`, `DotPlotSeries`, `StreamGraphSeries`, `EmptyPointMode` (manejo de huecos/nulos).

### 2.3. Variaciones, Composición, Presupuesto y Flujo de Fondos
- **`WaterfallSeries`**: puente de variaciones acumuladas (ingresos → gastos → provisiones → excedente neto).
- **`VarianceSeries`** y **`DivergingBarChart`** / **`TornadoChart`** / **`MirrorBarChart`**: desviaciones positivas vs negativas contra presupuesto o período anterior.
- **`ParetoChart`**: barras + curva acumulada porcentual (análisis 80/20 de morosidad, concentración de cartera o gastos).
- **`PieChart`** / **`PieSeries`** (`PieLabelFormat`, `PieLabelPosition`, `SliceClickedEventArgs`), **`TreeMapChart`**, **`SunburstChart`**, **`FunnelChart`**, **`PyramidChart`**, **`MekkoChart`** / **`MosaicChart`**, **`SlopeChart`**, **`DumbbellChart`**, **`BumpChart`**.
- **`SankeyChart`** (`SankeyNode`, `SankeyLink`) y **`AlluvialChart`** (`AlluvialNode`, `AlluvialLink`): flujo de fondos entre captaciones, colocaciones, liquidez e inversiones.

### 2.4. Series Financieras e Indicadores Técnicos
- **`FinancialChart`** (`FinancialPoint` OHLC), **`CandlestickSeries`**, **`OhlcSeries`**, **`HiloSeries`**, **`HeikinAshiChart`**, **`RenkoChart`** (`Brick`), **`KagiChart`** (`KagiSegment`), **`PointAndFigureSeries`**.
- **Indicadores y tendencias**: `SMAIndicator`, `EMAIndicator`, `WMAIndicator`, `BollingerBandsIndicator`, `MovingAverageSeries` (`MovingAverageType`), `ChartTrendlineSeries` (`Trendline`, `TrendlineType`), `IFinancialChartOverlaySeries`.

### 2.5. Distribución, Riesgo, Calendarios y Procesos
- **Estadística y dispersión**: `HistogramSeries` (`HistogramBin`), `BoxPlotSeries` (`BoxPlotDataPoint`), `ViolinPlotChart`, `DensityPlotChart`, `RidgelineChart`, `ScatterSeries`, `ScatterLineSeries`, `BubbleSeries`, `ErrorBarSeries` (`ErrorBarMode`), `HexbinChart`, `ContourPlot`, `StripPlotChart`, `BeeswarmPlotChart`.
- **Matrices, calendarios y cronogramas**: `HeatmapChart`, `CalendarHeatmapChart` (intensidad diaria de transacciones o cierres), `MatrixChart`, `TableChart` (`TableChartColumn`), `EventTimelineChart`, `GanttChart`, `SwimlaneChart`, `SpiralTimeline`.
- **Multivariable, redes y mapas**: `RadarChart`/`RadarSeries`, `PolarChart`/`PolarLineSeries`/`PolarAreaChart`/`NightingaleRoseChart`/`RadialBarChart`, `ParallelCoordinatesChart`, `OrganizationChart`, `FlowChart`, `NetworkChart`, `ForceDirectedGraph`, `IndentedTreeChart`, `RadialTreeChart`, `IcicleChart`, `CirclePackingChart`, `ChordDiagramChart`, `ArcDiagramChart`, `VennDiagramChart`, `ShapeMap` / `ChoroplethMap` (`ShapeLayer` GeoJSON, `BubbleLayer`, `HeatmapLayer`, `MarkerLayer`, `LineLayer`, `VectorLayer`, `PieChartMapLayer`, `MapProjection`).

---

## 3. Interactividad, Anotaciones Regulatorias y Exportación

- **Tooltips y seguimiento**:
  - `ChartTooltip` (`TooltipDataContext` para plantillas personalizadas con `x:DataType`).
  - `ChartTrackball` (`TrackballMode`, `TrackballDisplayMode`) y `CrosshairMode`.
- **Zoom, rango y selección**:
  - `ZoomMode` (`ChartZoomEventArgs`, `ChartZoomResetEventArgs`) y `ChartRangeSelector` (selector deslizante de ventana temporal).
  - `ChartSelectionMode`, `ChartSelectionChangingEventArgs` (cancelable/editable) y `ChartSelectionChangedEventArgs`.
  - `DataPointClickedEventArgs`, `DataPointHoveredEventArgs`.
- **Anotaciones y bandas de umbral (`ChartAnnotation` / `ChartPlotBand`)**:
  - `LineAnnotation` (línea de meta o límite regulatorio), `BandAnnotation` / `ChartPlotBand` (zona de alerta/objetivo con `PlotBandTextAlignment`), `TextAnnotation`, `ArrowLineAnnotation`, `RectangleAnnotation`, `EllipseAnnotation`.
- **Exportación**: `ChartExportResult`, `ChartExportCompletedEventArgs`, `ChartExportFailedEventArgs`.

---

## 4. Ejemplo AXAML (`ComboChart` con `CompiledBindings` y `ChartPlotBand`)

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:charts="using:Avalonia.Controls.Charts"
             xmlns:vm="using:MiApp.ViewModels"
             x:DataType="vm:ResumenCarteraViewModel">
  <charts:ComboChart Title="Colocación vs Índice de Morosidad"
                     CrosshairMode="Both"
                     ZoomMode="X">
    <charts:ComboChart.XAxis>
      <charts:CategoryAxis Title="Mes" />
    </charts:ComboChart.XAxis>
    <charts:ComboChart.YAxis>
      <charts:NumericalAxis Title="Cartera (USD)" />
    </charts:ComboChart.YAxis>
    <charts:ComboChart.Series>
      <charts:BarSeries Title="Cartera Bruta"
                        ItemsSource="{Binding PuntosMensuales}" />
      <charts:LineSeries Title="Morosidad (%)"
                         ItemsSource="{Binding PuntosMorosidad}" />
    </charts:ComboChart.Series>
  </charts:ComboChart>
</UserControl>
```
