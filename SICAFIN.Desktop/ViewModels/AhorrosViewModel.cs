using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Captaciones operativas: busca la libreta por número, deposita, retira,
/// cobra cargos y capitaliza con retención. Una consulta + un comando por acción.
/// </summary>
public sealed partial class AhorrosViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;

    [ObservableProperty]
    private string _numeroCuenta = string.Empty;

    [ObservableProperty]
    private decimal _monto;

    [ObservableProperty]
    private int _diasInteres = 30;

    [ObservableProperty]
    private Guid _medioPagoId;

    [ObservableProperty]
    private Guid? _turnoId;

    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private CuentaAhorroDto? _cuenta;

    public ObservableCollection<MedioPagoDto> Medios { get; } = [];

    public AhorrosViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public AhorrosViewModel() : this(null!, null!) { }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        try
        {
            Ocupado = true;
            var medios = await _mediador.Send(new ListarMediosPago(true), ct);
            if (medios.EsExitoso)
            {
                Medios.Clear();
                foreach (var m in medios.Valor) Medios.Add(m);
                if (MedioPagoId == Guid.Empty)
                {
                    var ef = Medios.FirstOrDefault(m => m.EsEfectivo)?.Id ?? Medios.FirstOrDefault()?.Id;
                    if (ef.HasValue) MedioPagoId = ef.Value;
                }
            }
            var turnos = await _mediador.Send(new ListarTurnos(null, true), ct);
            if (turnos.EsExitoso) TurnoId = turnos.Valor.FirstOrDefault(t => t.Estado == "Abierto")?.Id;
            var r = await _mediador.Send(new ObtenerCuentaAhorro(NumeroCuenta.Trim()), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Cuenta = r.Valor;
            Aviso = $"Saldo {r.Valor.Saldo:N2} · {r.Valor.Estado}.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task DepositarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Cuenta is null) { Error = "Busque la libreta primero."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new DepositarAhorro(
                Cuenta.Id, Monto, MedioPagoId, _sesion.UsuarioId, TurnoId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Depósito registrado y contabilizado.";
            NumeroCuenta = Cuenta.NumeroCuenta;
            await BuscarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task RetirarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Cuenta is null) { Error = "Busque la libreta primero."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new RetirarAhorro(
                Cuenta.Id, Monto, MedioPagoId, _sesion.UsuarioId, TurnoId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Retiro registrado y contabilizado.";
            NumeroCuenta = Cuenta.NumeroCuenta;
            await BuscarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task CobrarCargoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Cuenta is null) { Error = "Busque la libreta primero."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AplicarCargoAhorro(Cuenta.Id, Monto, _sesion.UsuarioId, "Ventanilla"), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Cargo cobrado a la libreta.";
            NumeroCuenta = Cuenta.NumeroCuenta;
            await BuscarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task CapitalizarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Cuenta is null) { Error = "Busque la libreta primero."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new CapitalizarInteresConRetencion(Cuenta.Id, DiasInteres, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Interés neto capitalizado: {r.Valor:N2}.";
            NumeroCuenta = Cuenta.NumeroCuenta;
            await BuscarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
