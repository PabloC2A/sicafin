using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SICAFIN.Desktop.ViewModels.Configuracion;

namespace SICAFIN.Desktop.Views.Configuracion;

public sealed partial class RespaldosView : UserControl
{
    public RespaldosView() => InitializeComponent();
    private async void Examinar(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not RespaldosViewModel vm || vm.Ocupado || !vm.PuedeGestionar) return;
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage?.CanOpen != true) { vm.Error = "El selector de archivos no está disponible en esta ventana."; return; }
        try
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            { Title = "Seleccionar respaldo de SICAFIN", AllowMultiple = false, FileTypeFilter = [new FilePickerFileType("Base de SICAFIN") { Patterns = ["*.db"] }] });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) vm.ArchivoRecuperar = path;
        }
        catch (Exception ex) { vm.Error = "No se pudo seleccionar el archivo: " + ex.Message; }
    }
}
