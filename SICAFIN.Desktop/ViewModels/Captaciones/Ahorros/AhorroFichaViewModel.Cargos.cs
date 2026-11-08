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

public sealed record CargoCuentaFila(CargoCuentaAhorroDto Cargo)
{
    public Guid Id => Cargo.Id;
    public string Nombre => Cargo.Nombre;
    public string Momento => Cargo.Momento;
    public decimal Valor => Cargo.Valor;
    public string ValorTexto => Cargo.TipoCalculo == "PorcentajeDelMonto" ? $"{Cargo.Valor:N2} %" : $"$ {Cargo.Valor:N2}";
    public decimal Pendiente => Cargo.MontoPendiente;
    public DateOnly? Vencimiento => Cargo.FechaVencimiento;
    public string Estado => Cargo.Estado;
    public EstadoCargoCuenta EstadoDominio => Enum.TryParse<EstadoCargoCuenta>(Cargo.Estado, out var estado)
        ? estado
        : EstadoCargoCuenta.Activo;
    public bool PuedeCobrar => Pendiente > 0 && Momento is not ("ActivacionCuenta" or "Retiro" or "CierreCuenta" or "SinActividad" or "Sobregiro");
    public bool PuedeExonerar => Pendiente > 0 && EstadoDominio is not (EstadoCargoCuenta.Exonerado or EstadoCargoCuenta.Inactivo);
    public bool PuedeInactivar => Momento is "Anual" or "Mensual" or "Semanal" && EstadoDominio != EstadoCargoCuenta.Inactivo;
    public string EstadoKind => EstadoDominio switch
    {
        EstadoCargoCuenta.Pagado => "success",
        EstadoCargoCuenta.Exonerado => "info",
        EstadoCargoCuenta.Inactivo => "cancelled",
        _ => "warning",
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

    public bool HayCargosCuenta => CargosCuenta.Count != 0;
    public bool HayCargosDisponiblesCuenta => CargosDisponiblesCuenta.Count != 0;
    public bool PuedeAsignarCargosCuenta => Cuenta?.EstaActiva == true && _sesion.Tiene(Permisos.AhorrosOperar);
    public bool PuedeConcederCargosCuenta => Cuenta?.EstaActiva == true && _sesion.Tiene(Permisos.ContabilidadRegistrar);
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

    partial void OnFechaVencimientoCargoCuentaChanged(DateTime? value) => AsignarCargoCuentaCommand.NotifyCanExecuteChanged();

    private bool PuedeAsignarCargoCuenta() =>
        PuedeAsignarCargosCuenta
        && CargoCuentaSeleccionado is not null
        && (!RequiereFechaCargoCuenta || !FechaVencimientoCargoInvalida)
        && (!RequiereFechaCargoCuenta || FechaVencimientoCargoCuenta.HasValue);

    [RelayCommand(CanExecute = nameof(PuedeAsignarCargoCuenta))]
    private async Task AsignarCargoCuentaAsync(CancellationToken ct)
    {
        if (!PuedeAsignarCargoCuenta() || Cuenta is null || CargoCuentaSeleccionado is not { } cargo) return;
        DateOnly? vencimiento = FechaVencimientoCargoCuenta is { } fecha
            ? DateOnly.FromDateTime(fecha)
            : null;

        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new AsignarCargoACuentaAhorro(
                Cuenta.Id, cargo.Id, _sesion.UsuarioId, vencimiento,
                PuedePersonalizarValorCargo ? ValorPersonalizadoCargoCuenta : null), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _navigationStore.MostrarExito($"{cargo.Nombre} fue asignado a la libreta.");
            await CargarCargosCuentaAsync(Cuenta.Id, ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Asignando cargo a la libreta...");
    }

    [RelayCommand]
    private void PagarCargoCuenta(CargoCuentaFila fila)
    {
        if (fila is null || !fila.PuedeCobrar) return;
        _navigationStore.ShowConfirmation(
            "Cobrar cargo",
            $"Se descontarán $ {fila.Pendiente:N2} del saldo disponible de la libreta.",
            "Cobrar",
            new AsyncRelayCommand(ct => EjecutarPagarCargoCuentaAsync(fila, ct)),
            details: [("Cargo:", fila.Nombre), ("Pendiente:", $"$ {fila.Pendiente:N2}")]);
    }

    private async Task EjecutarPagarCargoCuentaAsync(CargoCuentaFila fila, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new PagarCargoCuentaAhorro(fila.Id, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Cargo {fila.Nombre} cobrado correctamente.");
            await BuscarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cobrando cargo...");
    }

    [RelayCommand]
    private void ExonerarCargoCuenta(CargoCuentaFila fila)
    {
        if (!PuedeConcederCargosCuenta || fila is null || !fila.PuedeExonerar) return;
        if (string.IsNullOrWhiteSpace(MotivoExoneracionCargo))
        {
            _navigationStore.MostrarError("Ingrese el motivo de la exoneración.");
            return;
        }

        string motivo = MotivoExoneracionCargo.Trim();
        _navigationStore.ShowConfirmation(
            "Exonerar cargo",
            $"Se perdonarán $ {fila.Pendiente:N2} pendientes. Esta concesión quedará registrada con su motivo.",
            "Exonerar",
            new AsyncRelayCommand(ct => EjecutarExonerarCargoCuentaAsync(fila, motivo, ct)),
            details: [("Cargo:", fila.Nombre), ("Motivo:", motivo)]);
    }

    private async Task EjecutarExonerarCargoCuentaAsync(CargoCuentaFila fila, string motivo, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new ExonerarCargoCuentaAhorro(
                fila.Id, motivo, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            MotivoExoneracionCargo = string.Empty;
            _navigationStore.MostrarExito($"Saldo pendiente de {fila.Nombre} exonerado.");
            if (Cuenta is not null) await CargarCargosCuentaAsync(Cuenta.Id, ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Exonerando cargo...");
    }

    [RelayCommand]
    private void InactivarCargoCuenta(CargoCuentaFila fila)
    {
        if (!PuedeConcederCargosCuenta || fila is null || !fila.PuedeInactivar) return;
        _navigationStore.ShowConfirmation(
            "Dar de baja el cargo recurrente",
            "El cargo dejará de generar vencimientos futuros en esta libreta.",
            "Dar de baja",
            new AsyncRelayCommand(ct => EjecutarInactivarCargoCuentaAsync(fila, ct)),
            isDanger: true,
            details: [("Cargo:", fila.Nombre)]);
    }

    private async Task EjecutarInactivarCargoCuentaAsync(CargoCuentaFila fila, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new InactivarCargoCuentaAhorro(fila.Id, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Cargo recurrente {fila.Nombre} dado de baja.");
            if (Cuenta is not null) await CargarCargosCuentaAsync(Cuenta.Id, ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Dando de baja el cargo...");
    }

    private async Task CargarCargosCuentaAsync(Guid cuentaId, CancellationToken ct)
    {
        var asignados = await _mediador.Send(new ListarCargosCuentaAhorro(cuentaId), ct);
        if (!asignados.EsExitoso)
        {
            _navigationStore.MostrarErrores(asignados.Errores);
            return;
        }

        var catalogo = await _mediador.Send(new ListarCargos(SoloActivos: true), ct);
        if (!catalogo.EsExitoso)
        {
            _navigationStore.MostrarErrores(catalogo.Errores);
            return;
        }

        CargosCuenta.Clear();
        foreach (var cargo in asignados.Valor.OrderBy(c => c.FechaVencimiento).ThenBy(c => c.Nombre))
            CargosCuenta.Add(new(cargo));

        CargosDisponiblesCuenta.Clear();
        foreach (var cargo in catalogo.Valor
                     .Where(c => c.AplicaA == "Ahorro" && c.Momento != "ActivacionCuenta")
                     .OrderBy(c => c.Nombre))
            CargosDisponiblesCuenta.Add(cargo);

        CargoCuentaSeleccionado = null;
        OnPropertyChanged(nameof(HayCargosCuenta));
        OnPropertyChanged(nameof(HayCargosDisponiblesCuenta));
        OnPropertyChanged(nameof(PuedeAsignarCargosCuenta));
        OnPropertyChanged(nameof(PuedeConcederCargosCuenta));
        OnPropertyChanged(nameof(PuedePersonalizarValorCargo));
    }
}
