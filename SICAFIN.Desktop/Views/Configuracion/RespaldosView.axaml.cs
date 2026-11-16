using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using SICAFIN.Desktop.Services;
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
        await vm.SeleccionarArchivoAsync(() => SelectorRespaldo.SeleccionarAsync(storage));
    }
}
