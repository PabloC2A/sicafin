using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

public sealed record ActividadFinancieraOpcion(string Codigo, string Nombre, string ClaseCuenta);

public sealed partial class PlanCuentasViewModel
{
    public ObservableCollection<ActividadFinancieraOpcion> ActividadesDisponibles { get; } = [];
    public ObservableCollection<MapeoActividadFinancieraDto> MapeosActividades { get; } = [];
    public ObservableCollection<CuentaDto> CuentasActividadCompatibles { get; } = [];

    [ObservableProperty] private ActividadFinancieraOpcion? _actividadSeleccionada;
    [ObservableProperty] private CuentaDto? _cuentaActividadSeleccionada;
    [ObservableProperty] private string? _errorActividades;

    public bool HayErrorActividades => !string.IsNullOrWhiteSpace(ErrorActividades);
    public bool MostrarSinActividades => !IsBusy && !HayErrorActividades && MapeosActividades.Count == 0;

    partial void OnErrorActividadesChanged(string? value)
    {
        OnPropertyChanged(nameof(HayErrorActividades));
        OnPropertyChanged(nameof(MostrarSinActividades));
        GuardarActividadCommand.NotifyCanExecuteChanged();
    }

    partial void OnActividadSeleccionadaChanged(ActividadFinancieraOpcion? value)
    {
        CuentaActividadSeleccionada = null;
        CuentasActividadCompatibles.Clear();
        if (value is not null)
            foreach (var cuenta in Cuentas.Where(c => c.Activa && c.Posteable && c.Tipo == value.ClaseCuenta))
                CuentasActividadCompatibles.Add(cuenta);
        GuardarActividadCommand.NotifyCanExecuteChanged();
    }

    partial void OnCuentaActividadSeleccionadaChanged(CuentaDto? value) => GuardarActividadCommand.NotifyCanExecuteChanged();

    private bool PuedeGuardarActividad() => PuedeEditarCuentas && !HayErrorActividades && ActividadSeleccionada is not null && CuentaActividadSeleccionada is not null;

    [RelayCommand(CanExecute = nameof(PuedeEditarCuentas))]
    private void EditarActividad(MapeoActividadFinancieraDto mapeo)
    {
        if (!PuedeEditarCuentas) return;
        ActividadSeleccionada = ActividadesDisponibles.FirstOrDefault(a => a.Codigo == mapeo.Actividad);
        CuentaActividadSeleccionada = CuentasActividadCompatibles.FirstOrDefault(c => c.Codigo == mapeo.CuentaCodigo);
    }

    [RelayCommand(CanExecute = nameof(PuedeGuardarActividad))]
    private async Task GuardarActividadAsync(CancellationToken ct)
    {
        if (!PuedeGuardarActividad() || ActividadSeleccionada is null || CuentaActividadSeleccionada is null) return;
        var existente = MapeosActividades.FirstOrDefault(m => m.Actividad == ActividadSeleccionada.Codigo);
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = existente is null
                ? await _mediador.Send(new CrearMapeoActividadFinanciera(
                    Enum.Parse<ActividadFinanciera>(ActividadSeleccionada.Codigo), CuentaActividadSeleccionada.Codigo, UsuarioActual()), ct)
                : await _mediador.Send(new ActualizarMapeoActividadFinanciera(
                    existente.Id, CuentaActividadSeleccionada.Codigo, UsuarioActual()), ct);
            if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
            _navigationStore.MostrarExito(existente is null ? "Actividad financiera configurada." : "Cuenta de la actividad actualizada.");
            await CargarActividadesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando actividad financiera...");
    }

    [RelayCommand(CanExecute = nameof(PuedeEditarCuentas))]
    private void EliminarActividad(MapeoActividadFinancieraDto mapeo)
    {
        if (!PuedeEditarCuentas) return;
        _navigationStore.ShowConfirmation(
            "Quitar cuenta de la actividad",
            $"Las operaciones que dependan de {NombreActividad(mapeo.Actividad)} quedarán bloqueadas hasta configurar otra cuenta.",
            "Quitar asignación",
            new AsyncRelayCommand(ct => EjecutarEliminarActividadAsync(mapeo, ct)),
            true,
            [("Actividad:", NombreActividad(mapeo.Actividad)), ("Cuenta:", mapeo.CuentaCodigo)]);
    }

    private async Task EjecutarEliminarActividadAsync(MapeoActividadFinancieraDto mapeo, CancellationToken ct)
    {
        if (!PuedeEditarCuentas) return;
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new EliminarMapeoActividadFinanciera(mapeo.Id, UsuarioActual()), ct);
            if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
            _navigationStore.MostrarExito("Asignación eliminada.");
            await CargarActividadesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task CargarActividadesAsync(CancellationToken ct)
    {
        await CargarCatalogoAsync(MapeosActividades, () => _mediador.Send(new ListarMapeosActividadFinanciera(), ct),
            error => ErrorActividades = error, "No se pudieron consultar las actividades financieras.", ct);
        OnPropertyChanged(nameof(MostrarSinActividades));
    }

    private void PrepararActividades()
    {
        if (ActividadesDisponibles.Count != 0) return;
        foreach (var actividad in Enum.GetValues<ActividadFinanciera>())
            ActividadesDisponibles.Add(new(actividad.ToString(), NombreActividad(actividad.ToString()), actividad.TiposPermitidos().Single().ToString()));
    }

    public static string NombreActividad(string codigo) => Enum.Parse<ActividadFinanciera>(codigo) switch
    {
        ActividadFinanciera.ActivoTransferencia => "Activo de transferencias",
        ActividadFinanciera.PasivoTransferencia => "Pasivo de transferencias",
        ActividadFinanciera.EfectivoBovedaPrincipal => "Efectivo en bóveda principal",
        ActividadFinanciera.EfectivoVentanilla => "Efectivo en ventanilla",
        ActividadFinanciera.FondoOrigen => "Fondo de origen",
        ActividadFinanciera.DividendosPorPagar => "Dividendos por pagar",
        ActividadFinanciera.BalanceInicialContra => "Contrapartida de saldos iniciales",
        ActividadFinanciera.ExcedentesPorDistribuir => "Excedentes por distribuir",
        _ => codigo,
    };
}
