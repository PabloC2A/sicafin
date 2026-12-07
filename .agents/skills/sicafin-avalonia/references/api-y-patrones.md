# API y patrones de Avalonia 12.2.0, DataGrid 12.1.2 y Avalonia.Headless 12.2.0 (C# 14)

Catálogo verificado contra `Avalonia 12.2.0`, `Avalonia.Controls.DataGrid 12.1.2` y `Avalonia.Headless 12.2.0` (`net10.0`).

## 1. Dónde SÍ y dónde NO usar Avalonia

- **SÍ**: software de escritorio profesional (finanzas, ERP, cajas, herramientas técnicas) que necesita respuesta inmediata, atajos de teclado, *data grids* densos, impresión/exportación local y cero navegador embebido pesado.
- **NO**: sitios públicos SEO/web-first donde el usuario no puede instalar un cliente (para eso usar web estándar).

## 2. AXAML con Compiled Bindings (`x:DataType`) y `DataGrid` 12.1.2

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:vm="using:MiApp.ViewModels"
             x:Class="MiApp.Views.MovimientosView"
             x:DataType="vm:MovimientosViewModel">
  <DockPanel Margin="16" LastChildFill="True">
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Spacing="8" Margin="0,0,0,12">
      <TextBox Width="260" Watermark="Buscar..." Text="{Binding Filtro}" />
      <Button Content="Actualizar" Command="{Binding CargarCommand}" />
    </StackPanel>

    <DataGrid ItemsSource="{Binding Filas}"
              AutoGenerateColumns="False"
              IsReadOnly="True"
              CanUserReorderColumns="True"
              CanUserResizeColumns="True"
              GridLinesVisibility="Horizontal">
      <DataGrid.Columns>
        <DataGridTextColumn Header="Fecha" Binding="{Binding Fecha, StringFormat='{}{0:yyyy-MM-dd}'}" Width="110" />
        <DataGridTextColumn Header="Detalle" Binding="{Binding Detalle}" Width="*" />
        <DataGridTextColumn Header="Monto" Binding="{Binding MontoTexto}" Width="120" />
      </DataGrid.Columns>
    </DataGrid>
  </DockPanel>
</UserControl>
```

## 3. Diálogos de archivos modernos (`StorageProvider` — sin APIs obsoletas)

```csharp
using Avalonia.Controls;
using Avalonia.Platform.Storage;

public static async Task<IStorageFile?> ElegirArchivoGuardarAsync(Visual origen, string nombreSugerido)
{
    var topLevel = TopLevel.GetTopLevel(origen);
    if (topLevel is null) return null;

    return await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
    {
        Title = "Guardar reporte",
        SuggestedFileName = nombreSugerido,
        DefaultExtension = "pdf",
        FileTypeChoices = [FilePickerFileTypes.Pdf],
    });
}
```

## 4. Pruebas sin pantalla con `Avalonia.Headless` 12.2.0

Tipos verificados en `Avalonia.Headless 12.2.0`: `AvaloniaHeadlessPlatformOptions`, `AvaloniaTestApplicationAttribute`, `AvaloniaTestIsolationAttribute`, `AvaloniaTestIsolationLevel`, `HeadlessUnitTestSession`, `HeadlessWindowExtensions`, `HeadlessRenderTimer`, `IHeadlessTouchPointer`.

```csharp
using Avalonia.Controls;
using Avalonia.Headless;

public static class SesionUiPrueba
{
    private static readonly HeadlessUnitTestSession Sesion = HeadlessUnitTestSession.StartNew(typeof(AppPrueba));

    public static Task EjecutarAsync(Func<Task> accion, CancellationToken ct) =>
        Sesion.Dispatch(accion, ct);
}

// Uso dentro de un [Fact] de xUnit v3:
await SesionUiPrueba.EjecutarAsync(async () =>
{
    var ventana = new Window { Content = new MovimientosView { DataContext = vm } };
    ventana.Show();
    try
    {
        await vm.CargarCommand.ExecuteAsync(null);
        Assert.NotEmpty(vm.Filas);
    }
    finally
    {
        ventana.Close();
    }
}, TestContext.Current.CancellationToken);
```

## 5. Antipatrones a evitar

- **Meter `DataGrid` o `ListBox` dentro de `<ScrollViewer>`**: le da altura infinita, desactiva la virtualización y crea miles de contenedores visuales.
- **Olvidar `x:DataType` en `DataTemplate`**: los bindings dentro de plantillas caen a reflexión y no validan errores al compilar.
- **Usar `OpenFileDialog` / `SaveFileDialog`**: eliminados desde Avalonia 11+; usar siempre `TopLevel.StorageProvider`.
- **Crear múltiples instancias de `HeadlessUnitTestSession` por cada test**: compartir una sola sesión por proceso/ensamblado para mantener el hilo UI estable y rápido.
