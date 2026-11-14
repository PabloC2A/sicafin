using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Domain.Ahorros;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

public sealed record CargoCuentaFila(CargoCuentaAhorroDto Cargo, DateOnly? FechaCorte = null)
{
    public Guid Id => Cargo.Id;
    public string Nombre => Cargo.Nombre;
    public string Momento => Cargo.Momento;
    public string MomentoTexto => Momento switch
    {
        "FechaEspecifica" => "Fecha específica", "ActivacionCuenta" => "Al activar", "CierreCuenta" => "Al cerrar",
        "SinActividad" => "Falta de actividad", _ => Momento,
    };
    public decimal Valor => Cargo.Valor;
    public string ValorTexto => Cargo.TipoCalculo == "PorcentajeDelMonto" ? $"{Cargo.Valor:N2} %" : $"$ {Cargo.Valor:N2}";
    public decimal Pendiente => Cargo.MontoPendiente;
    public DateOnly? Vencimiento => Cargo.FechaVencimiento;
    public string Estado => Cargo.Estado;
    public string Situacion => EstadoDominio == EstadoCargoCuenta.Activo
        ? Pendiente > 0 && Vencimiento is { } fecha
            ? fecha < (FechaCorte ?? DateOnly.FromDateTime(DateTime.Now)) ? "Vencido"
                : fecha == (FechaCorte ?? DateOnly.FromDateTime(DateTime.Now)) ? "Vence hoy" : "Vigente"
            : "Vigente"
        : Estado;
    public EstadoCargoCuenta? EstadoDominio => Enum.TryParse<EstadoCargoCuenta>(Cargo.Estado, out var estado) && Enum.IsDefined(estado)
        ? estado : null;
    public bool PuedeCobrar => EstadoDominio == EstadoCargoCuenta.Activo && Pendiente > 0 && Momento is not ("ActivacionCuenta" or "Retiro" or "CierreCuenta" or "SinActividad" or "Sobregiro");
    public bool PuedeExonerar => EstadoDominio == EstadoCargoCuenta.Activo && Pendiente > 0;
    public bool PuedeInactivar => Momento is "Anual" or "Mensual" or "Semanal" && EstadoDominio == EstadoCargoCuenta.Activo;
    public string EstadoKind => EstadoDominio switch
    {
        EstadoCargoCuenta.Pagado => "success",
        EstadoCargoCuenta.Exonerado => "info",
        EstadoCargoCuenta.Inactivo => "cancelled",
        _ => Situacion == "Vencido" ? "cancelled" : "warning",
    };
}

public sealed partial class AhorroFichaViewModel
{
    public ObservableCollection<CargoCuentaFila> CargosCuenta { get; } = [];
    public ObservableCollection<CargoDto> CargosDisponiblesCuenta { get; } = [];

    [ObservableProperty] private CargoDto? _cargoCuentaSeleccionado;
    [ObservableProperty] private DateTime? _fechaVencimientoCargoCuenta;
    [ObservableProperty] private bool _fechaVencimientoCargoInvalida;
    partial void OnFechaVencimientoCargoInvalidaChanged(bool value) => AsignarCargoCuentaCommand.NotifyCanExecuteChanged();
    [ObservableProperty] private decimal? _valorPersonalizadoCargoCuenta;
    [ObservableProperty] private string _motivoExoneracionCargo = string.Empty;

    [ObservableProperty] private string? _errorCargos;
    public bool HayErrorCargos => !string.IsNullOrWhiteSpace(ErrorCargos);
    public bool MostrarSinCargos => !HayCargosCuenta && !HayErrorCargos && !IsBusy;
    partial void OnErrorCargosChanged(string? value) { OnPropertyChanged(nameof(HayErrorCargos)); OnPropertyChanged(nameof(MostrarSinCargos)); NotificarPermisosCargos(); }

    public bool HayCargosCuenta => CargosCuenta.Count != 0;
    public bool HayCargosDisponiblesCuenta => CargosDisponiblesCuenta.Count != 0;
    public bool PuedeAsignarCargosCuenta => Cuenta?.EstaActiva == true && !IsBusy && !HayErrorConsulta && !HayErrorCargos && _sesion.Tiene(Permisos.AhorrosOperar);
    public bool PuedeConcederCargosCuenta => Cuenta?.EstaActiva == true && !IsBusy && !HayErrorConsulta && !HayErrorCargos && _sesion.Tiene(Permisos.ContabilidadRegistrar);
    public bool RequiereFechaCargoCuenta => CargoCuentaSeleccionado?.Momento is "FechaEspecifica" or "Semanal";
    public bool PuedePersonalizarValorCargo => PuedeConcederCargosCuenta;
    public string EtiquetaValorCargoCuenta => CargoCuentaSeleccionado?.TipoCalculo == "PorcentajeDelMonto"
        ? "Porcentaje personalizado"
        : "Valor personalizado";
    public string SimboloValorCargoCuenta => CargoCuentaSeleccionado?.TipoCalculo == "PorcentajeDelMonto" ? "%" : "$";

    partial void OnCargoCuentaSeleccionadoChanged(CargoDto? value)
    {
        FechaVencimientoCargoCuenta = null;
        ValorPersonalizadoCargoCuenta = null;
        OnPropertyChanged(nameof(RequiereFechaCargoCuenta));
        OnPropertyChanged(nameof(EtiquetaValorCargoCuenta));
        OnPropertyChanged(nameof(SimboloValorCargoCuenta));
        AsignarCargoCuentaCommand.NotifyCanExecuteChanged();
    }

    partial void OnValorPersonalizadoCargoCuentaChanged(decimal? value) => AsignarCargoCuentaCommand.NotifyCanExecuteChanged();

    partial void OnFechaVencimientoCargoCuentaChanged(DateTime? value) => AsignarCargoCuentaCommand.NotifyCanExecuteChanged();

    private bool PuedeAsignarCargoCuenta() =>
        PuedeAsignarCargosCuenta
        && CargoCuentaSeleccionado is not null && CargosDisponiblesCuenta.Contains(CargoCuentaSeleccionado)
        && (ValorPersonalizadoCargoCuenta is null or > 0)
        && (!RequiereFechaCargoCuenta || !FechaVencimientoCargoInvalida)
        && (!RequiereFechaCargoCuenta || FechaVencimientoCargoCuenta.HasValue);

    [RelayCommand(CanExecute = nameof(PuedeAsignarCargoCuenta))]
    private async Task AsignarCargoCuentaAsync(CancellationToken ct)
    {
        if (!PuedeAsignarCargoCuenta() || Cuenta is null || CargoCuentaSeleccionado is not { } cargo) return;
        DateOnly? vencimiento = FechaVencimientoCargoCuenta is { } fecha
            ? DateOnly.FromDateTime(fecha)
            : null;
        var cuentaId = Cuenta.Id;
        var valor = PuedePersonalizarValorCargo ? ValorPersonalizadoCargoCuenta : null;

        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new AsignarCargoACuentaAhorro(
                cuentaId, cargo.Id, _sesion.UsuarioId, vencimiento, valor), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _navigationStore.MostrarExito($"{cargo.Nombre} fue asignado a la libreta.");
            if (Cuenta?.Id == cuentaId) await CargarCargosCuentaAsync(cuentaId, ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Asignando cargo a la libreta...");
    }

    [RelayCommand]
    private void PagarCargoCuenta(CargoCuentaFila fila)
    {
        if (!PuedeAsignarCargosCuenta || fila is null || !fila.PuedeCobrar || !CargosCuenta.Contains(fila)) return;
        _navigationStore.ShowConfirmation(
            "Cobrar cargo",
            $"Se descontarán $ {fila.Pendiente:N2} del saldo disponible de la libreta.",
            "Cobrar",
            CrearAccionFicha(new PagarCargoCuentaAhorro(fila.Id, _sesion.UsuarioId), Cuenta!.Id, Permisos.AhorrosOperar, $"Cargo {fila.Nombre} cobrado correctamente."),
            details: [("Cargo:", fila.Nombre), ("Pendiente:", $"$ {fila.Pendiente:N2}")]);
    }

    [RelayCommand]
    private void ExonerarCargoCuenta(CargoCuentaFila fila)
    {
        if (!PuedeConcederCargosCuenta || fila is null || !fila.PuedeExonerar || !CargosCuenta.Contains(fila)) return;
        if (string.IsNullOrWhiteSpace(MotivoExoneracionCargo) || MotivoExoneracionCargo.Trim().Length > 500)
        {
            _navigationStore.MostrarError("Ingrese el motivo de la exoneración.");
            return;
        }

        string motivo = MotivoExoneracionCargo.Trim();
        _navigationStore.ShowConfirmation(
            "Exonerar cargo",
            $"Se perdonarán $ {fila.Pendiente:N2} pendientes. Esta concesión quedará registrada con su motivo.",
            "Exonerar",
            CrearAccionFicha(new ExonerarCargoCuentaAhorro(fila.Id, motivo, _sesion.UsuarioId), Cuenta!.Id, Permisos.ContabilidadRegistrar, $"Saldo pendiente de {fila.Nombre} exonerado.", () => MotivoExoneracionCargo = string.Empty),
            details: [("Cargo:", fila.Nombre), ("Motivo:", motivo)]);
    }

    [RelayCommand]
    private void InactivarCargoCuenta(CargoCuentaFila fila)
    {
        if (!PuedeConcederCargosCuenta || fila is null || !fila.PuedeInactivar || !CargosCuenta.Contains(fila)) return;
        _navigationStore.ShowConfirmation(
            "Dar de baja el cargo recurrente",
            "El cargo dejará de generar vencimientos futuros en esta libreta.",
            "Dar de baja",
            CrearAccionFicha(new InactivarCargoCuentaAhorro(fila.Id, _sesion.UsuarioId), Cuenta!.Id, Permisos.ContabilidadRegistrar, $"Cargo recurrente {fila.Nombre} dado de baja."),
            isDanger: true,
            details: [("Cargo:", fila.Nombre)]);
    }

    private async Task CargarCargosCuentaAsync(Guid cuentaId, CancellationToken ct)
    {
        ErrorCargos = null;
        CargosCuenta.Clear(); CargosDisponiblesCuenta.Clear(); CargoCuentaSeleccionado = null;
        try
        {
            var asignados = await _mediador.Send(new ListarCargosCuentaAhorro(cuentaId), ct);
            ct.ThrowIfCancellationRequested();
            if (Cuenta?.Id != cuentaId) return;
            if (!asignados.EsExitoso)
            {
                ErrorCargos = "No se pudieron consultar los cargos. Actualice la libreta antes de gestionarlos.";
                _navigationStore.MostrarErrores(asignados.Errores); return;
            }
            foreach (var cargo in asignados.Valor.OrderBy(c => c.FechaVencimiento).ThenBy(c => c.Nombre))
                CargosCuenta.Add(new(cargo, _fecha.Hoy));
            var catalogo = await _mediador.Send(new ListarCargos(SoloActivos: true), ct);
            ct.ThrowIfCancellationRequested();
            if (Cuenta?.Id != cuentaId) return;
            if (!catalogo.EsExitoso)
            {
                ErrorCargos = "Los cargos asignados se consultaron; el catálogo no está disponible. Actualice la libreta.";
                _navigationStore.MostrarErrores(catalogo.Errores); return;
            }
            foreach (var cargo in catalogo.Valor.Where(c => c.AplicaA == "Ahorro" && c.Momento != "ActivacionCuenta").OrderBy(c => c.Nombre))
                CargosDisponiblesCuenta.Add(cargo);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            ErrorCargos = "No se pudieron completar los cargos. Actualice la libreta.";
            _navigationStore.MostrarErrorInesperado(ex);
        }
        finally
        {
            OnPropertyChanged(nameof(HayCargosCuenta)); OnPropertyChanged(nameof(HayCargosDisponiblesCuenta));
            OnPropertyChanged(nameof(MostrarSinCargos)); NotificarPermisosCargos();
        }
    }

    private void NotificarPermisosCargos()
    {
        OnPropertyChanged(nameof(PuedeAsignarCargosCuenta)); OnPropertyChanged(nameof(PuedeConcederCargosCuenta));
        OnPropertyChanged(nameof(PuedePersonalizarValorCargo)); AsignarCargoCuentaCommand.NotifyCanExecuteChanged();
    }
}
