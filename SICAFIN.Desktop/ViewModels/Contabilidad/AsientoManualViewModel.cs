using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Desktop.Controls.Accounting;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Asiento manual con partida doble sobre el editor de asientos.
/// </summary>
public sealed partial class AsientoManualViewModel : ViewModelBase
{
    private bool _registrado;
    private long _revisionContexto;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida; var version = _sesion.Version; var revision = _revisionContexto;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionContexto;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, CapturarContexto(), TokenVida, ct);

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private string _tipoAsiento = "Diario";

    [ObservableProperty]
    private DateTime? _fecha;

    [ObservableProperty]
    private string _detalle = string.Empty;

    [ObservableProperty]
    private string? _beneficiario;

    public string[] TiposAsiento { get; } = ["Diario", "Ingresos", "Egresos"];

    public ObservableCollection<JournalEntryLine> Lineas { get; } =
    [
        new(),
        new(),
    ];

    /// <summary>
    /// Balance en vivo para la barra superior y el bloqueo del Guardar:
    /// solo cuentan las partidas con cuenta y monto (la misma regla del Registrar).
    /// </summary>
    public decimal TotalDebe => Lineas.Where(EsPartidaValida).Sum(l => l.Debit ?? 0m);

    public decimal TotalHaber => Lineas.Where(EsPartidaValida).Sum(l => l.Credit ?? 0m);

    public decimal DiferenciaAsiento => TotalDebe - TotalHaber;

    public bool EstaBalanceado =>
        TotalDebe > 0 && DiferenciaAsiento == 0 && Lineas.Count(EsPartidaValida) >= 2;

    private readonly Dictionary<string, string> _nombresCuentas = new(StringComparer.OrdinalIgnoreCase);
    [ObservableProperty] private bool _cargandoCuentas;
    [ObservableProperty] private string _ayudaCuentas = "El nombre de la cuenta se consulta a partir de su código.";

    public string AyudaImportes { get; } = $"Importes en USD. Ejemplo de formato: {1234.56m:N2}. Complete solo debe o haber por línea.";
    public bool TienePartidasOmitidas => Lineas.Any(l => !EsPartidaValida(l) &&
        ((l.Debit ?? 0m) != 0m || (l.Credit ?? 0m) != 0m));
    public bool TieneImportesInvalidos => Lineas.Any(l => l.HasErrors ||
        (l.Debit ?? 0m) < 0m || (l.Credit ?? 0m) < 0m ||
        ((l.Debit ?? 0m) > 0m && (l.Credit ?? 0m) > 0m) ||
        Math.Round(l.Debit ?? 0m, 2) != (l.Debit ?? 0m) ||
        Math.Round(l.Credit ?? 0m, 2) != (l.Credit ?? 0m));
    public string EstadoRegistro => IsBusy ? "Guardando registro" : PuedeRegistrar() ? "Listo para guardar"
        : TieneImportesInvalidos ? "Revisar importes" : EstaBalanceado ? "Completar datos" : Lineas.Count(EsPartidaValida) < 2 ? "Completar partidas" : "Revisar importes";
    public string EstadoRegistroKind => PuedeRegistrar() ? "success"
        : TieneImportesInvalidos || (Lineas.Count(EsPartidaValida) >= 2 && DiferenciaAsiento != 0m) ? "error" : "pending";
    public bool HayDiferencia => DiferenciaAsiento != 0m;
    public string BalanceDetalle
    {
        get
        {
            if (TienePartidasOmitidas) return "Complete el código de las líneas con importe o quite esas líneas antes de guardar.";
            if (TieneImportesInvalidos) return "Corrija los importes marcados: use números no negativos, máximo dos decimales y solo debe o haber por línea.";
            if (Lineas.Count(EsPartidaValida) < 2) return "Complete al menos dos partidas con código e importe: una al debe y otra al haber.";
            if (DiferenciaAsiento != 0m) return $"Diferencia de $ {Math.Abs(DiferenciaAsiento):N2}: ajuste las partidas.";
            if (Fecha is null) return "Los importes cuadran. Falta elegir la fecha del registro.";
            if (string.IsNullOrWhiteSpace(Detalle)) return "Los importes cuadran. Falta escribir el detalle del registro.";
            return "Los importes cuadran y los campos requeridos están completos. Al guardar se validan las cuentas y el período.";
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(HasErrors)) NotificarBalance();
    }

    public AsientoManualViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Guardando registro...";
        Fecha = fecha.Ahora.Date;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        Lineas.CollectionChanged += AlCambiarColeccion;
        SuscribirLineas();
        IniciarCarga(CargarNombresCuentasAsync, ex =>
        {
            AyudaCuentas = "No se pudieron consultar los nombres. Puede reintentar con Actualizar nombres.";
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }

    private void AlCambiarColeccion(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
            foreach (JournalEntryLine linea in e.OldItems)
            {
                linea.PropertyChanged -= AlCambiarLinea;
                _lineasSuscritas.Remove(linea);
            }
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var linea in _lineasSuscritas) linea.PropertyChanged -= AlCambiarLinea;
            _lineasSuscritas.Clear();
        }
        SuscribirLineas();
        NotificarBalance();
    }

    private readonly HashSet<JournalEntryLine> _lineasSuscritas = [];

    [RelayCommand]
    private async Task CargarNombresCuentasAsync(CancellationToken ct)
    {
        if (CargandoCuentas) return;
        using var vida = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var token = vida.Token;
        var revision = ++_revisionContexto;
        CargandoCuentas = true;
        AyudaCuentas = "Consultando nombres de cuentas…";
        try
        {
            var r = await EnviarAsync(new ListarPlanCuentas(SoloActivas: false), token);
            token.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                AyudaCuentas = "No se pudieron consultar los nombres. Puede reintentar con Actualizar nombres.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            _nombresCuentas.Clear();
            foreach (var cuenta in r.Valor) _nombresCuentas[cuenta.Codigo] = cuenta.Nombre;
            foreach (var linea in Lineas) ActualizarNombre(linea);
            AyudaCuentas = "El nombre se consulta por código. Las cuentas y el período se validan al guardar.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            AyudaCuentas = "No se pudieron consultar los nombres. Puede reintentar con Actualizar nombres.";
            _navigationStore.MostrarErrorInesperado(ex);
        }
        finally { if (revision == _revisionContexto) CargandoCuentas = false; }
    }

    protected override void AlDesactivar()
    {
        _revisionContexto++;
        CargandoCuentas = false;
    }

    private void ActualizarNombre(JournalEntryLine linea) => linea.AccountName =
        _nombresCuentas.TryGetValue(linea.AccountCode.Trim(), out var nombre) ? nombre : string.Empty;

    private void SuscribirLineas()
    {
        foreach (var linea in Lineas)
        {
            linea.PropertyChanged -= AlCambiarLinea;
            linea.PropertyChanged += AlCambiarLinea;
            _lineasSuscritas.Add(linea);
            ActualizarNombre(linea);
        }
    }

    private void AlCambiarLinea(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(JournalEntryLine.AccountCode) && sender is JournalEntryLine linea)
            ActualizarNombre(linea);
        if (e.PropertyName is nameof(JournalEntryLine.HasErrors)
            or nameof(JournalEntryLine.AccountCode)
            or nameof(JournalEntryLine.Debit)
            or nameof(JournalEntryLine.Credit))
        {
            NotificarBalance();
        }
    }

    private void NotificarBalance()
    {
        OnPropertyChanged(nameof(TotalDebe));
        OnPropertyChanged(nameof(TotalHaber));
        OnPropertyChanged(nameof(DiferenciaAsiento));
        OnPropertyChanged(nameof(EstaBalanceado));
        OnPropertyChanged(nameof(BalanceDetalle));
        OnPropertyChanged(nameof(EstadoRegistro));
        OnPropertyChanged(nameof(EstadoRegistroKind));
        OnPropertyChanged(nameof(HayDiferencia));
        OnPropertyChanged(nameof(TienePartidasOmitidas));
        OnPropertyChanged(nameof(TieneImportesInvalidos));
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    private static bool EsPartidaValida(JournalEntryLine l) =>
        !string.IsNullOrWhiteSpace(l.AccountCode) && ((l.Debit ?? 0m) > 0 || (l.Credit ?? 0m) > 0);

    partial void OnFechaChanged(DateTime? value)
    {
        RevalidarSiTieneError(nameof(Fecha), ValidarFecha);
        NotificarBalance();
    }

    partial void OnDetalleChanged(string value)
    {
        RevalidarSiTieneError(nameof(Detalle), ValidarDetalle);
        NotificarBalance();
    }

    [ObservableProperty] private bool _fechaInvalida;
    partial void OnFechaInvalidaChanged(bool value) => RegistrarCommand.NotifyCanExecuteChanged();

    private bool PuedeRegistrar() => !_registrado && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar) && !FechaInvalida && !IsBusy && !HasErrors && EstaBalanceado && !TieneImportesInvalidos && !TienePartidasOmitidas
        && Fecha is not null && !string.IsNullOrWhiteSpace(Detalle);

    private bool ValidarFecha()
    {
        bool valido = Fecha is not null && !FechaInvalida;
        AsignarError(nameof(Fecha), valido ? null : "Elija la fecha del registro.");
        return valido;
    }

    private bool ValidarDetalle()
    {
        bool valido = !string.IsNullOrWhiteSpace(Detalle);
        AsignarError(nameof(Detalle), valido ? null : "Escriba el detalle.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        LimpiarErrores();

        bool valido = ValidarFecha();
        valido &= ValidarDetalle();
        if (!valido)
        {
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        if (TieneImportesInvalidos || TienePartidasOmitidas)
        {
            _navigationStore.MostrarError(BalanceDetalle);
            return;
        }

        var partidas = Lineas
            .Where(EsPartidaValida)
            .Select(l => new PartidaDto(l.AccountCode.Trim(), l.Debit ?? 0m, l.Credit ?? 0m))
            .ToList();
        if (partidas.Count < 2)
        {
            _navigationStore.MostrarError("Mínimo dos partidas (una al debe y una al haber).");
            return;
        }

        var debe = partidas.Sum(p => p.Debe);
        var haber = partidas.Sum(p => p.Haber);
        if (debe <= 0 || debe != haber)
        {
            _navigationStore.MostrarError($"El registro no cuadra: débito {debe:N2} vs crédito {haber:N2}.");
            return;
        }

        if (_registrado || IsBusy || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar)) return;
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var fecha = Fecha;
            if (fecha is null)
            {
                return;
            }

            var r = await EnviarAsync(new RegistrarAsientoManual(
                TipoAsiento, DateOnly.FromDateTime(fecha.Value.Date), Detalle.Trim(),
                string.IsNullOrWhiteSpace(Beneficiario) ? null : Beneficiario.Trim(),
                usuarioId, partidas), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _registrado = true;
            RegistrarCommand.NotifyCanExecuteChanged();
            _navigationStore.MostrarExito($"Asiento {r.Valor} publicado.");
            _navigationStore.SolicitarNavegacion(Rutas.LibroDiario);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore.SolicitarNavegacion(Rutas.LibroDiario);
    }
}
