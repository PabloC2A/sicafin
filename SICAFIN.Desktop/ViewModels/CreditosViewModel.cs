using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Colocaciones: cartera vencida (cobranza) + detalle con tabla francesa.
/// Patrón Master-Detail con dos consultas paginadas por demanda.
/// </summary>
public sealed partial class CreditosViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly IServicioReportes _reportes;

    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private CreditoDto? _detalle;

    [ObservableProperty]
    private decimal _montoCobro;

    [ObservableProperty]
    private Guid _medioPagoId;

    [ObservableProperty]
    private Guid? _turnoId;

    [ObservableProperty]
    private bool _permitirExcedente;

    public ObservableCollection<FilaCarteraDto> Vencida { get; } = [];
    public ObservableCollection<MedioPagoDto> Medios { get; } = [];
    public ObservableCollection<SolicitudReestructuraDto> Solicitudes { get; } = [];

    [ObservableProperty]
    private int _mesesExtra = 3;

    [ObservableProperty]
    private int _mesesGracia;

    [ObservableProperty]
    private string _motivoReestructura = string.Empty;
    public string AvisoDetalle => Vencida.Count == 0
        ? "Sin cartera vencida al corte. Seleccione un crédito para ver su tabla."
        : $"{Vencida.Count} créditos vencidos. Seleccione para ver la tabla.";

    public CreditosViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes)
    {
        _mediador = mediador;
        _sesion = sesion;
        _reportes = reportes;
    }

    public CreditosViewModel() : this(null!, null!, null!) { }

    [RelayCommand]
    private async Task CargarVencidaAsync(CancellationToken ct)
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
            var r = await _mediador.Send(new ListarCarteraVencida(), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Vencida.Clear();
            foreach (var f in r.Valor) Vencida.Add(f);
            OnPropertyChanged(nameof(AvisoDetalle));
            Aviso = AvisoDetalle;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task VerDetalleAsync(Guid creditoId, CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ObtenerCredito(creditoId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Detalle = r.Valor;
            MontoCobro = r.Valor.Cuotas.FirstOrDefault(c => c.Estado == "Pendiente")?.Total ?? 0;
            var s = await _mediador.Send(new ListarSolicitudesReestructura(creditoId), ct);
            Solicitudes.Clear();
            if (s.EsExitoso) foreach (var x in s.Valor) Solicitudes.Add(x);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task PagarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Detalle is null) { Error = "Seleccione un crédito."; return; }
        if (MontoCobro <= 0) { Error = "El monto debe ser mayor a cero."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new PagarCuota(
                Detalle.Id, MontoCobro, MedioPagoId, _sesion.UsuarioId, TurnoId, null, null, PermitirExcedente), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Pago registrado en ventanilla y contabilizado.";
            await VerDetalleAsync(Detalle.Id, ct);
            await CargarVencidaAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task ExportarCarteraAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        try
        {
            Ocupado = true;
            if (Vencida.Count == 0) await CargarVencidaAsync(ct);
            var pdf = _reportes.CarteraVencidaPdf([.. Vencida], "Cartera vencida al corte");
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "reportes");
            Directory.CreateDirectory(dir);
            var ruta = Path.Combine(dir, $"cartera-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
            await File.WriteAllBytesAsync(ruta, pdf, ct);
            Aviso = ruta;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task ExportarTablaAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Detalle is null) { Error = "Seleccione un crédito."; return; }
        try
        {
            Ocupado = true;
            var pdf = _reportes.TablaAmortizacionPdf(Detalle);
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "reportes");
            Directory.CreateDirectory(dir);
            var ruta = Path.Combine(dir, $"tabla-{Detalle.NumeroCredito}-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
            await File.WriteAllBytesAsync(ruta, pdf, ct);
            Aviso = ruta;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task SolicitarReestructuraAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Detalle is null) { Error = "Seleccione un crédito."; return; }
        if (string.IsNullOrWhiteSpace(MotivoReestructura)) { Error = "El motivo es obligatorio."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new SolicitarReestructura(
                Detalle.Id, Domain.Creditos.TipoReestructura.ExtensionPlazo,
                MesesExtra, MesesGracia, null, MotivoReestructura.Trim(), _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Solicitud enviada a gerencia (4-ojos).";
            await VerDetalleAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task AprobarReestructuraAsync(Guid solicitudId, CancellationToken ct)
    {
        Error = null; Aviso = null;
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AprobarReestructura(solicitudId, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Aprobada. Use Aplicar para regenerar la tabla.";
            if (Detalle is not null) await VerDetalleAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task AplicarReestructuraAsync(Guid solicitudId, CancellationToken ct)
    {
        Error = null; Aviso = null;
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AplicarReestructura(solicitudId, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Tabla regenerada sobre el saldo.";
            if (Detalle is not null) await VerDetalleAsync(Detalle.Id, ct);
            await CargarVencidaAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
