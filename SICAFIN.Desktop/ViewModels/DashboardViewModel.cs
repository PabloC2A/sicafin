using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Desktop.Services;
using SICAFIN.Infrastructure;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Tablero de caja: fecha operativa, usuario y buzón por agencia.
/// Una consulta de agencias + una de pendientes; marcar leída por aviso.
/// </summary>
public sealed partial class DashboardViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;

    [ObservableProperty]
    private string _usuario = string.Empty;

    [ObservableProperty]
    private string _rol = string.Empty;

    [ObservableProperty]
    private DateOnly _hoy;

    [ObservableProperty]
    private int _pendientes;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private string? _error;

    public ObservableCollection<NotificacionDto> Avisos { get; } = [];
    public ObservableCollection<FilaTableroProcesoDto> Procesos { get; } = [];

    public DashboardViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public DashboardViewModel() : this(null!, null!) { }

    private async Task<Guid> AgenciaOperativaAsync(CancellationToken ct)
    {
        var s = await _mediador.Send(new ListarSucursales(), ct);
        if (!s.EsExitoso || s.Valor.Count == 0) return Guid.Empty;
        return s.Valor.FirstOrDefault(x => x.EsMatriz)?.Id
            ?? s.Valor.FirstOrDefault(x => x.Codigo == InicializadorBaseDatos.CodigoSucursalUnica)?.Id
            ?? s.Valor[0].Id;
    }

    public async Task CargarAsync(Guid sucursalId, CancellationToken ct = default)
    {
        Error = null;
        try
        {
            Hoy = DateOnly.FromDateTime(DateTime.Now);
            Usuario = _sesion.Sesion?.Codigo ?? string.Empty;
            Rol = _sesion.Sesion?.Rol ?? string.Empty;
            if (sucursalId == Guid.Empty)
                sucursalId = await AgenciaOperativaAsync(ct);
            if (sucursalId == Guid.Empty) { Aviso = "Sin agencia operativa."; return; }
            var r = await _mediador.Send(new ListarPendientes(sucursalId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Avisos.Clear();
            foreach (var n in r.Valor) Avisos.Add(n);
            Pendientes = Avisos.Count;
            Aviso = Pendientes > 0 ? $"Hay {Pendientes} avisos por atender." : "Caja al día.";
            var t = await _mediador.Send(new TableroProcesos(), ct);
            Procesos.Clear();
            if (t.EsExitoso) foreach (var p in t.Valor) Procesos.Add(p);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
    }

    [RelayCommand]
    private async Task RefrescarAsync(CancellationToken ct) => await CargarAsync(Guid.Empty, ct);

    [RelayCommand]
    private async Task EjecutarMoraAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            var r = await _mediador.Send(new CalificarMoraDiaria(_sesion.UsuarioId), ct);
            Aviso = r.EsExitoso ? $"Mora calificada: {r.Valor} créditos." : string.Join(" ", r.Errores.Select(e => e.Mensaje));
            await CargarAsync(Guid.Empty, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
    }

    [RelayCommand]
    private async Task EjecutarProvisionAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            var hoy = Hoy == default ? DateOnly.FromDateTime(DateTime.Now) : Hoy;
            var r = await _mediador.Send(new GenerarProvisionMensual(hoy.Year, hoy.Month, _sesion.UsuarioId), ct);
            Aviso = r.EsExitoso ? $"Provisión generada: {r.Valor} créditos." : string.Join(" ", r.Errores.Select(e => e.Mensaje));
            await CargarAsync(Guid.Empty, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
    }

    [RelayCommand]
    private async Task EjecutarInteresAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            var r = await _mediador.Send(new EjecutarInteresMensual(30, _sesion.UsuarioId), ct);
            Aviso = r.EsExitoso ? $"Interés capitalizado: {r.Valor} libretas." : string.Join(" ", r.Errores.Select(e => e.Mensaje));
            await CargarAsync(Guid.Empty, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
    }

    [RelayCommand]
    private async Task MarcarLeidaAsync(Guid notificacionId, CancellationToken ct)
    {
        Error = null;
        try
        {
            var r = await _mediador.Send(new MarcarNotificacionLeida(notificacionId, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            var item = Avisos.FirstOrDefault(a => a.Id == notificacionId);
            if (item is not null) Avisos.Remove(item);
            Pendientes = Avisos.Count;
            Aviso = Pendientes > 0 ? $"Hay {Pendientes} avisos por atender." : "Caja al día.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
    }
}
