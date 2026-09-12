using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Aportes y excedentes: cuentas con valor por pagar, reparto de asamblea
/// y pago por ventanilla. Una consulta y un comando por acción.
/// </summary>
public sealed partial class AportesViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;

    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private int _ejercicio = DateTime.Now.Year - 1;

    [ObservableProperty]
    private decimal _montoTotal;

    [ObservableProperty]
    private Guid _medioPagoId;

    [ObservableProperty]
    private Guid? _turnoId;

    [ObservableProperty]
    private FilaExcedenteDto? _seleccionada;

    public ObservableCollection<FilaExcedenteDto> Pendientes { get; } = [];
    public ObservableCollection<MedioPagoDto> Medios { get; } = [];

    public AportesViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public AportesViewModel() : this(null!, null!) { }

    [RelayCommand]
    private async Task CargarAsync(CancellationToken ct)
    {
        Error = null;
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
            var r = await _mediador.Send(new ListarCuentasConExcedente(), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Pendientes.Clear();
            foreach (var f in r.Valor) Pendientes.Add(f);
            Aviso = Pendientes.Count == 0 ? "Sin excedentes por pagar." : $"{Pendientes.Count} cuentas por pagar.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task DistribuirAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (MontoTotal <= 0) { Error = "El monto debe ser mayor a cero."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new DistribuirExcedentes(Ejercicio, MontoTotal, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Excedentes {Ejercicio} repartidos a {r.Valor} cuentas.";
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task PagarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Seleccionada is null) { Error = "Seleccione una cuenta."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new PagarDividendo(
                Seleccionada.CuentaId, MedioPagoId, _sesion.UsuarioId, TurnoId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Excedente pagado: {r.Valor:N2}.";
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
