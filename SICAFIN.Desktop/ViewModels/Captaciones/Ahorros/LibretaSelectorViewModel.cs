using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
public sealed partial class LibretaSelectorViewModel : ViewModelBase
{
    private readonly NavigationStore _navegacion;
    private readonly Action<CuentaAhorroDto> _seleccionar;
    public IReadOnlyList<CuentaAhorroDto> Libretas { get; }
    public string Titulo { get; }
    [ObservableProperty] private CuentaAhorroDto? _seleccionada;
    partial void OnSeleccionadaChanged(CuentaAhorroDto? value) => ContinuarCommand.NotifyCanExecuteChanged();
    public LibretaSelectorViewModel(IEnumerable<CuentaAhorroDto> libretas, bool deposito, NavigationStore navegacion, Action<CuentaAhorroDto> seleccionar)
    {
        Libretas = libretas.Where(c => c.EstaActiva).ToArray();
        Titulo = deposito ? "Elegir libreta para depositar" : "Elegir libreta para retirar";
        _navegacion = navegacion;
        _seleccionar = seleccionar;
    }
    private bool PuedeContinuar() => !TokenVida.IsCancellationRequested && Seleccionada is { EstaActiva: true } && Libretas.Contains(Seleccionada);
    [RelayCommand(CanExecute = nameof(PuedeContinuar))]
    private void Continuar()
    {
        if (!PuedeContinuar() || Seleccionada is not { } cuenta) return;
        _navegacion.CloseModal();
        _seleccionar(cuenta);
    }
    [RelayCommand] private void Cancelar() => _navegacion.CloseModal();
}
