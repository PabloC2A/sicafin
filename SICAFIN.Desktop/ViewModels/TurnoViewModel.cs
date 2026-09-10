using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Ventanilla: apertura con fondo, movimientos y cierre con conteo.
/// El turno abierto es el candado del efectivo (ver Ventanilla).
/// </summary>
public sealed partial class TurnoViewModel : ViewModelBase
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
    private TurnoCajaDto? _abierto;

    [ObservableProperty]
    private Guid _cajaId;

    [ObservableProperty]
    private Guid _personalId;

    [ObservableProperty]
    private decimal _fondoInicial;

    [ObservableProperty]
    private decimal _conteoFisico;

    public ObservableCollection<TurnoCajaDto> Turnos { get; } = [];
    public ObservableCollection<CajaDto> Cajas { get; } = [];
    public ObservableCollection<PersonalDto> Personal { get; } = [];

    public TurnoViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public TurnoViewModel() : this(null!, null!) { }

    [RelayCommand]
    private async Task CargarAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            var cajas = await _mediador.Send(new ListarCajas(true), ct);
            if (cajas.EsExitoso)
            {
                Cajas.Clear();
                foreach (var c in cajas.Valor) Cajas.Add(c);
                if (CajaId == Guid.Empty && Cajas.Count > 0) CajaId = Cajas[0].Id;
            }
            var personal = await _mediador.Send(new ListarPersonal(true), ct);
            if (personal.EsExitoso)
            {
                Personal.Clear();
                foreach (var p in personal.Valor) Personal.Add(p);
                if (PersonalId == Guid.Empty && Personal.Count > 0) PersonalId = Personal[0].Id;
            }
            var r = await _mediador.Send(new ListarTurnos(null, true), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Turnos.Clear();
            foreach (var t in r.Valor) Turnos.Add(t);
            Abierto = Turnos.FirstOrDefault(t => t.Estado == "Abierto");
            Aviso = Abierto is null ? "Sin turno abierto." : $"Turno abierto: sistema {Abierto.SaldoSistema:N2}.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task AbrirAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AbrirTurno(CajaId, PersonalId, FondoInicial, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Turno abierto con fondo.";
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task CerrarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Abierto is null) { Error = "No hay turno abierto."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new CerrarTurno(Abierto.Id, ConteoFisico, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Turno cerrado. Diferencia auditada en el detalle.";
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
