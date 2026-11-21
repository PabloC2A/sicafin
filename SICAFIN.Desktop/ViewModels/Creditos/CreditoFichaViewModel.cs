using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Parámetro de navegación hacia las pantallas operativas del crédito.
/// </summary>
public sealed record CreditoParams(Guid CreditoId, Guid? SolicitudId = null, SocioFichaContext? OrigenSocio = null);

/// <summary>
/// Ficha del crédito: buscador, cabecera, tabla francesa, transacciones,
/// garantes/garantías y accesos a cobrar, aprobar, desembolsar y reestructurar.
/// </summary>
public sealed partial class CreditoFichaViewModel : ViewModelBase
{
    private long _revisionCarga;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var revision = _revisionCarga;
        var credito = Credito?.Id;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga && credito == Credito?.Id;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto();
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, contexto, TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly ObservadorSesion _observadorSesion;
    private readonly IServicioReportes _reportes;
    private readonly IExportadorReportes _exportador;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    [ObservableProperty]
    private string _busquedaNumeroCredito = string.Empty;

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private ClienteDto? _socioTitular;

    [ObservableProperty]
    private ProductoCreditoDto? _productoCredito;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CreditoDto> CreditosDelSocio { get; } = [];
    public ObservableCollection<CuotaDto> Cuotas { get; } = [];
    public ObservableCollection<GaranteDto> Garantes { get; } = [];
    public ObservableCollection<GarantiaDto> Garantias { get; } = [];
    public ObservableCollection<TransaccionDto> Transacciones { get; } = [];
    public ObservableCollection<ProductoCreditoDto> ProductosCredito { get; } = [];

    public string EncabezadoNombre => SocioTitular?.NombreCompleto ?? (Credito is null ? string.Empty : $"Crédito {Credito.NumeroCredito}");
    public string EncabezadoInfo => Credito is null
        ? string.Empty
        : $"{ProductoCredito?.Nombre ?? "Crédito"} · Aprobado $ {Credito.MontoAprobado:N2} · Saldo $ {Credito.SaldoCapital:N2}";
    public string Iniciales
    {
        get
        {
            var nombre = SocioTitular?.Nombres;
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return "CR";
            }

            var ap = SocioTitular?.Apellidos;
            return nombre[..1].ToUpperInvariant() + (string.IsNullOrWhiteSpace(ap) ? string.Empty : ap[..1].ToUpperInvariant());
        }
    }

    public string BadgeKind => Credito?.Estado switch
    {
        nameof(EstadoCredito.Activo) => "success",
        nameof(EstadoCredito.Aprobado) => "active",
        nameof(EstadoCredito.Solicitado) => "pending",
        nameof(EstadoCredito.Rechazado) => "cancelled",
        nameof(EstadoCredito.Pagado) => "success",
        _ => "active",
    };

    public bool PuedeSolicitarCredito => PermisosPorRuta.PuedeNavegar(Rutas.SolicitudCredito, _sesion.Tiene);

    public bool PuedeCobrar => PuedeEditar && PermisosPorRuta.PuedeNavegar(Rutas.CobroCredito, _sesion.Tiene)
        && Credito?.PuedeCobrarse == true;
    public bool PuedeAbrirCobranza => PuedeCobrar || (PuedeEditar
        && Credito is { SaldoAFavor: > 0m } or { PuedeReversarUltimoPago: true }
        && AjustesCobranzaCredito.PuedeRevisar(Credito, _sesion));
    public string TextoAccionCobranza => PuedeCobrar ? "Cobrar" : "Revisar pagos y saldo a favor";
    public bool PuedeAprobar => PuedeEditar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar) && Credito?.PuedeAprobarse == true;
    public bool PuedeDesembolsar => PuedeEditar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosDesembolsar) && Credito?.PuedeDesembolsarse == true;
    public bool PuedeReestructurar => PuedeEditar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosSolicitar) && Credito?.PuedeReestructurarse == true;

    public bool HayCuotas => Cuotas.Count > 0;
    public bool HayTransacciones => Transacciones.Count > 0;

    public decimal? ProximaCuota => Credito?.ProximaCuota?.SaldoPendiente;

    public CreditoFichaViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes, NavigationStore navigationStore, IDialogService dialogos, IExportadorReportes? exportador = null)
    {
        BusyMessage = "Consultando crédito...";
        _mediador = mediador;
        _sesion = sesion;
        _observadorSesion = new ObservadorSesion(sesion, AlCambiarPermisos);
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        _reportes = reportes;
        _exportador = exportador ?? new ExportadorReportes();
        Cuotas.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayCuotas));
        Transacciones.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayTransacciones));
    }

    protected override void AlActivar() => _observadorSesion.Iniciar();

    protected override void AlDesactivar() => _observadorSesion.Detener();

    private void AlCambiarPermisos()
    {
        OnPropertyChanged(nameof(PuedeSolicitarCredito));
        OnPropertyChanged(nameof(PuedeCobrar));
        OnPropertyChanged(nameof(PuedeAbrirCobranza));
        OnPropertyChanged(nameof(TextoAccionCobranza));
        OnPropertyChanged(nameof(PuedeAprobar));
        OnPropertyChanged(nameof(PuedeDesembolsar));
        OnPropertyChanged(nameof(PuedeReestructurar));
    }

    partial void OnCreditoChanged(CreditoDto? value)
    {
        Cuotas.Clear();
        Garantes.Clear();
        Garantias.Clear();
        Transacciones.Clear();
        if (value != null)
        {
            foreach (var c in value.Cuotas.OrderBy(x => x.Numero))
            {
                Cuotas.Add(c);
            }

            foreach (var g in value.Garantes)
            {
                Garantes.Add(g);
            }

            foreach (var g in value.Garantias)
            {
                Garantias.Add(g);
            }

            foreach (var t in value.Transacciones.OrderByDescending(x => x.Fecha))
            {
                Transacciones.Add(t);
            }
        }

        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(EncabezadoInfo));
        OnPropertyChanged(nameof(BadgeKind));
        OnPropertyChanged(nameof(PuedeCobrar));
        OnPropertyChanged(nameof(PuedeAprobar));
        OnPropertyChanged(nameof(PuedeDesembolsar));
        OnPropertyChanged(nameof(PuedeReestructurar));
        OnPropertyChanged(nameof(ProximaCuota));
    }

    partial void OnSocioTitularChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(Iniciales));
    }

    partial void OnProductoCreditoChanged(ProductoCreditoDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoInfo));
    }

    public SocioFichaContext? OrigenSocio { get; private set; }
    public bool TieneOrigenSocio => OrigenSocio is not null;
    public void EstablecerOrigenSocio(SocioFichaContext? origen)
    {
        OrigenSocio = origen;
        OnPropertyChanged(nameof(TieneOrigenSocio));
    }

    [RelayCommand]
    private void VolverAFichaSocio()
    {
        if (OrigenSocio is { } origen) _navigationStore.SolicitarNavegacion(Rutas.FichaSocio, origen);
    }

    public void CargarPorId(Guid creditoId)
    {
        _revisionCarga++;
        IniciarCarga(ct => CargarDatosCompletosAsync(creditoId, ct), _navigationStore.MostrarErrorInesperado);
    }

    public void CargarPorSocio(Guid socioId)
    {
        IniciarCarga(ct => CargarCreditosDeSocioAsync(socioId, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        _revisionCarga++;
        if (string.IsNullOrWhiteSpace(BusquedaNumeroCredito))
        {
            _navigationStore.MostrarError("Ingrese un número de operación de crédito (ej: CRE-01-000001).");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var numero = BusquedaNumeroCredito.Trim();
            if (Credito != null && Credito.NumeroCredito.Equals(numero, StringComparison.OrdinalIgnoreCase))
            {
                await CargarDatosCompletosAsync(Credito.Id, ct);
                return;
            }

            var existente = CreditosDelSocio.FirstOrDefault(c => c.NumeroCredito.Equals(numero, StringComparison.OrdinalIgnoreCase));
            if (existente != null)
            {
                await CargarDatosCompletosAsync(existente.Id, ct);
                return;
            }

            var resultado = await EnviarAsync(new ObtenerCreditoPorNumero(numero), ct);
            ct.ThrowIfCancellationRequested();
            if (resultado.EsExitoso)
            {
                await CargarDatosCompletosAsync(resultado.Valor.Id, ct);
                return;
            }
            ErrorCarga = "No se pudo consultar el crédito. Revise el número antes de operar; los datos previos se conservan si existen.";
            _navigationStore.MostrarErrores(resultado.Errores);
        }, ex => { ErrorCarga = "No se pudo consultar el crédito. Actualice antes de operar."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        var vigente = CapturarContexto();
        _dialogos.MostrarSelectorSocio(
            socio => { if (vigente()) IniciarCarga(ct => CargarCreditosDeSocioAsync(socio.Id, ct), _navigationStore.MostrarErrorInesperado); },
            SocioTitular?.NumeroDocumento ?? string.Empty);
    }

    [RelayCommand]
    private async Task SeleccionarCreditoAsync(CreditoDto credito, CancellationToken ct)
    {
        _revisionCarga++;
        await CargarDatosCompletosAsync(credito.Id, ct);
    }

    [RelayCommand]
    private void IrSolicitud()
    {
        if (TokenVida.IsCancellationRequested || !PuedeSolicitarCredito) return;

        _navigationStore.SolicitarNavegacion(Rutas.SolicitudCredito);
    }

    [RelayCommand]
    private void Cobrar()
    {
        if (TokenVida.IsCancellationRequested || Credito is not { } credito || !PuedeAbrirCobranza)
        {
            return;
        }

        var ruta = PuedeCobrar ? Rutas.CobroCredito : Rutas.AjustesCobranzaCredito;
        _navigationStore.SolicitarNavegacion(ruta, new CreditoParams(credito.Id));
    }

    [RelayCommand]
    private void IrAprobacion()
    {
        if (TokenVida.IsCancellationRequested || !PuedeAprobar || Credito is not { } credito) return;
        _navigationStore.SolicitarNavegacion(Rutas.AprobacionCredito, new CreditoParams(credito.Id));
    }

    [RelayCommand]
    private void IrDesembolso()
    {
        if (TokenVida.IsCancellationRequested || !PuedeDesembolsar || Credito is not { } credito) return;
        _navigationStore.SolicitarNavegacion(Rutas.DesembolsoCredito, new CreditoParams(credito.Id));
    }

    [RelayCommand]
    private void IrCartera()
    {
        if (Credito is null)
        {
            _navigationStore.SolicitarNavegacion(Rutas.CarteraCredito);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.CarteraCredito, new CreditoParams(Credito.Id));
    }

    [RelayCommand]
    private async Task ExportarTablaPdfAsync(CancellationToken ct)
    {
        if (IsBusy || TokenVida.IsCancellationRequested) return;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        ct = ligada.Token;
        var contexto = CapturarContexto();
        bool Vigente() => !ct.IsCancellationRequested && contexto();
        if (Credito is not { } credito)
        {
            _navigationStore.MostrarError("Consulte un crédito primero para generar su tabla de amortización.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var pdf = await Task.Run(() => _reportes.TablaAmortizacionPdf(credito), ct);
            if (!Vigente()) return;

            var ruta = await _exportador.GuardarYAbrirAsync(
                pdf, GuardadorReportes.NombreUnico($"tabla-{credito.NumeroCredito}", "pdf"), ct);
            if (!Vigente()) return;
            _navigationStore.MostrarExito($"Tabla de amortización exportada en:\n{ruta}", "Reporte Generado");
        }, ex => { if (Vigente()) _navigationStore.MostrarErrorInesperado(ex, "Error al exportar PDF"); }, mensaje: "Generando tabla de amortización en PDF...");
    }

    private async Task CargarCreditosDeSocioAsync(Guid socioId, CancellationToken ct)
    {
        _revisionCarga++;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ListarCreditos(socioId), ct);
            if (!r.EsExitoso)
            {
                ErrorCarga = "No se pudieron consultar los créditos del socio.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            if (r.Valor.Count == 0)
            {
                ErrorCarga = "El socio consultado aún no tiene créditos. Los datos previos se conservan si existen.";
                _navigationStore.MostrarError("El socio aún no tiene créditos.");
                return;
            }

            CreditosDelSocio.Clear();
            foreach (var c in r.Valor)
            {
                CreditosDelSocio.Add(c);
            }

            var principal = r.Valor.FirstOrDefault(c => c.EstaActivo) ?? r.Valor[0];
            await CargarDatosCompletosAsync(principal.Id, ct);
        }, ex => { ErrorCarga = "No se pudieron consultar los créditos del socio. Intente nuevamente."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    private async Task CargarDatosCompletosAsync(Guid creditoId, CancellationToken ct)
    {
        ErrorCarga = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ObtenerCredito(creditoId), ct);
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                ErrorCarga = "No se pudo consultar el crédito. Intente nuevamente desde su ficha; los datos previos se conservan si existen.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            SocioTitular = null;
            ProductoCredito = null;
            Credito = r.Valor;
            BusquedaNumeroCredito = Credito.NumeroCredito;

            var rSocio = await EnviarAsync(new ConsultarCliente(Credito.ClienteId), ct);
            if (rSocio.EsExitoso)
            {
                SocioTitular = rSocio.Valor;
            }

            if (ProductosCredito.Count == 0)
            {
                var rProd = await EnviarAsync(new ListarProductosCredito(SoloActivos: false), ct);
                if (rProd.EsExitoso)
                {
                    foreach (var p in rProd.Valor)
                    {
                        ProductosCredito.Add(p);
                    }
                }
            }

            ProductoCredito = ProductosCredito.FirstOrDefault(p => p.Id == Credito.ProductoCreditoId);
        }, ex => { ErrorCarga = "No se pudo completar la consulta del crédito. Actualice antes de operar."; _navigationStore.MostrarErrorInesperado(ex); });
    }
}
