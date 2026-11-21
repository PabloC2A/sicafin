using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Threading;
using System.ComponentModel;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion;

namespace SICAFIN.Desktop.Views.Configuracion;

public sealed partial class RespaldosView : UserControl
{
    private RespaldosViewModel? _observado;
    public RespaldosView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Observar(DataContext as RespaldosViewModel);
        DetachedFromVisualTree += (_, _) => Observar(null);
        AttachedToVisualTree += (_, _) => Observar(DataContext as RespaldosViewModel);
        AddHandler(KeyDownEvent, AlPresionarTecla, RoutingStrategies.Tunnel);
    }
    private void Observar(RespaldosViewModel? vm)
    {
        if (_observado is not null) _observado.PropertyChanged -= AlCambiarPropiedad;
        _observado = vm;
        if (vm is not null) vm.PropertyChanged += AlCambiarPropiedad;
    }
    private void AlCambiarPropiedad(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RespaldosViewModel.RevisandoRecuperacion) || _observado is null) return;
        var revisar = _observado.RevisandoRecuperacion;
        Dispatcher.UIThread.Post(() =>
        {
            if (_observado?.RevisandoRecuperacion != revisar) return;
            this.FindControl<Button>(revisar ? "CancelarRevisionButton" : "PrepararButton")?.Focus();
        });
    }
    private void AlPresionarTecla(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || _observado is not { RevisandoRecuperacion: true, Ocupado: false } vm) return;
        vm.CancelarRevisionCommand.Execute(null);
        e.Handled = true;
    }
    private async void Examinar(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not RespaldosViewModel vm || vm.Ocupado || !vm.PuedeGestionar) return;
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage?.CanOpen != true) { vm.Error = "El selector de archivos no está disponible en esta ventana."; return; }
        await vm.SeleccionarArchivoAsync(() => SelectorRespaldo.SeleccionarAsync(storage));
    }
}
