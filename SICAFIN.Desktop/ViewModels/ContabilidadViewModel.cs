using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>Línea editable del asiento manual (una partida debe o haber).</summary>
public sealed partial class LineaPartida : ObservableObject
{
    [ObservableProperty]
    private string _cuentaCodigo = string.Empty;

    [ObservableProperty]
    private decimal _debe;

    [ObservableProperty]
    private decimal _haber;
}

/// <summary>
/// Libro, balance y operación contable: asiento manual con partida doble,
/// reverso del seleccionado y cierre de período o por agencia.
/// </summary>
public sealed partial class ContabilidadViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly IServicioReportes _reportes;

    [ObservableProperty]
    private DateOnly _desde = new(DateTime.Now.Year, DateTime.Now.Month, 1);

    [ObservableProperty]
    private DateOnly _hasta = DateOnly.FromDateTime(DateTime.Now);

    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _archivo;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private string _tipoAsiento = "Diario";

    [ObservableProperty]
    private string _detalle = string.Empty;

    [ObservableProperty]
    private string? _beneficiario;

    [ObservableProperty]
    private string _motivoReverso = string.Empty;

    [ObservableProperty]
    private LineaDiarioDto? _seleccionada;

    [ObservableProperty]
    private Guid _sucursalId;

    [ObservableProperty]
    private string? _comentarioCierre;

    public string[] TiposAsiento { get; } = ["Diario", "Ingresos", "Egresos"];
    public ObservableCollection<LineaDiarioDto> Diario { get; } = [];
    public ObservableCollection<BalanceLineaDto> Balance { get; } = [];
    public ObservableCollection<LineaPartida> Lineas { get; } =
    [
        new() { CuentaCodigo = "1.1.01.05.05" },
        new() { CuentaCodigo = "2.1.01.35.05" }
    ];
    public ObservableCollection<SucursalDto> Sucursales { get; } = [];

    public decimal TotalDebe => Lineas.Sum(l => l.Debe);
    public decimal TotalHaber => Lineas.Sum(l => l.Haber);
    public bool Balancea => TotalDebe > 0 && TotalDebe == TotalHaber;

    public ContabilidadViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes)
    {
        _mediador = mediador;
        _sesion = sesion;
        _reportes = reportes;
    }

    public ContabilidadViewModel() : this(null!, null!, null!) { }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            var sucs = await _mediador.Send(new ListarSucursales(), ct);
            if (sucs.EsExitoso)
            {
                Sucursales.Clear();
                foreach (var s in sucs.Valor) Sucursales.Add(s);
                if (SucursalId == Guid.Empty)
                {
                    var matriz = Sucursales.FirstOrDefault(x => x.EsMatriz)?.Id
                        ?? Sucursales.FirstOrDefault(x => x.Codigo == OficinaUnica.CodigoSucursal)?.Id
                        ?? Sucursales.FirstOrDefault()?.Id;
                    if (matriz.HasValue) SucursalId = matriz.Value;
                }
            }
            var d = await _mediador.Send(new ConsultarLibroDiario(Desde, Hasta), ct);
            if (!d.EsExitoso) { Error = string.Join(" ", d.Errores.Select(e => e.Mensaje)); return; }
            Diario.Clear();
            foreach (var l in d.Valor) Diario.Add(l);

            var b = await _mediador.Send(new ConsultarBalanceComprobacion(Desde.Year, Desde.Month), ct);
            if (!b.EsExitoso) { Error = string.Join(" ", b.Errores.Select(e => e.Mensaje)); return; }
            Balance.Clear();
            foreach (var l in b.Valor) Balance.Add(l);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task ExportarAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            await ConsultarAsync(ct);
            if (Diario.Count == 0 && Balance.Count == 0) { Error = "Nada por exportar."; return; }
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "reportes");
            Directory.CreateDirectory(dir);
            var sello = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            if (Diario.Count > 0)
            {
                var pdf = _reportes.LibroDiarioPdf(
                    [.. Diario], $"Libro diario {Desde:yyyy-MM-dd} a {Hasta:yyyy-MM-dd}");
                var ruta = Path.Combine(dir, $"libro-{sello}.pdf");
                await File.WriteAllBytesAsync(ruta, pdf, ct);
                Archivo = ruta;
            }
            if (Balance.Count > 0)
            {
                var xls = _reportes.BalanceExcel([.. Balance]);
                var ruta = Path.Combine(dir, $"balance-{sello}.xlsx");
                await File.WriteAllBytesAsync(ruta, xls, ct);
                Archivo = ruta;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private void AgregarLinea() => Lineas.Add(new LineaPartida());

    [RelayCommand]
    private void QuitarLinea(LineaPartida? linea)
    {
        if (linea is not null && Lineas.Count > 2) Lineas.Remove(linea);
        OnPropertyChanged(nameof(TotalDebe));
        OnPropertyChanged(nameof(TotalHaber));
        OnPropertyChanged(nameof(Balancea));
    }

    [RelayCommand]
    private async Task RegistrarAsientoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        var partidas = Lineas
            .Where(l => !string.IsNullOrWhiteSpace(l.CuentaCodigo) && (l.Debe > 0 || l.Haber > 0))
            .Select(l => new PartidaDto(l.CuentaCodigo.Trim(), l.Debe, l.Haber))
            .ToList();
        if (string.IsNullOrWhiteSpace(Detalle)) { Error = "El detalle es obligatorio."; return; }
        if (partidas.Count < 2) { Error = "Mínimo dos partidas (una al debe y una al haber)."; return; }
        if (partidas.Sum(p => p.Debe) != partidas.Sum(p => p.Haber) || partidas.Sum(p => p.Debe) <= 0)
        {
            Error = $"El asiento no balancea: debe {partidas.Sum(p => p.Debe):N2} vs haber {partidas.Sum(p => p.Haber):N2}.";
            return;
        }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new RegistrarAsientoManual(
                TipoAsiento, DateOnly.FromDateTime(DateTime.Now), Detalle.Trim(),
                string.IsNullOrWhiteSpace(Beneficiario) ? null : Beneficiario.Trim(),
                _sesion.UsuarioId, partidas), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Asiento {r.Valor} publicado.";
            await ConsultarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task ReversarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Seleccionada?.AsientoId is not { } id) { Error = "Seleccione una línea del diario."; return; }
        if (string.IsNullOrWhiteSpace(MotivoReverso)) { Error = "El motivo del reverso es obligatorio."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ReversarAsiento(id, MotivoReverso.Trim(), _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Reverso {r.Valor} publicado.";
            await ConsultarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task CerrarPeriodoAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new CerrarPeriodo(Desde.Year, Desde.Month, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Período {Desde.Year}-{Desde.Month:D2} cerrado.";
            await ConsultarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task CerrarAgenciaAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (SucursalId == Guid.Empty) { Error = "Seleccione la agencia."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new RegistrarCierreContable(
                SucursalId, Hasta, _sesion.UsuarioId,
                string.IsNullOrWhiteSpace(ComentarioCierre) ? null : ComentarioCierre.Trim()), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Candado al {Hasta:yyyy-MM-dd} registrado.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
