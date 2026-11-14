using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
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
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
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
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly IServicioReportes _reportes;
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

    public bool PuedeCobrar => PuedeEditar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar) && Credito?.PuedeCobrarse == true;
    public bool PuedeAprobar => PuedeEditar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar) && Credito?.PuedeAprobarse == true;
    public bool PuedeDesembolsar => PuedeEditar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosDesembolsar) && Credito?.PuedeDesembolsarse == true;
    public bool PuedeReestructurar => PuedeEditar && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosSolicitar) && Credito?.PuedeReestructurarse == true;

    public bool HayCuotas => Cuotas.Count > 0;
    public bool HayTransacciones => Transacciones.Count > 0;

    public decimal? ProximaCuota => Credito?.ProximaCuota?.SaldoPendiente;

    public CreditoFichaViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes, NavigationStore navigationStore, IDialogService dialogos)
    {
        BusyMessage = "Consultando crédito...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        _reportes = reportes;
        Cuotas.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayCuotas));
        Transacciones.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayTransacciones));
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
        IniciarCarga(ct => CargarDatosCompletosAsync(creditoId, ct), _navigationStore.MostrarErrorInesperado);
    }

    public void CargarPorSocio(Guid socioId)
    {
        IniciarCarga(ct => CargarCreditosDeSocioAsync(socioId, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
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

            var resultado = await _mediador.Send(new ObtenerCreditoPorNumero(numero), ct);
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
        _dialogos.MostrarSelectorSocio(
            socio => IniciarCarga(ct => CargarCreditosDeSocioAsync(socio.Id, ct), _navigationStore.MostrarErrorInesperado),
            SocioTitular?.NumeroDocumento ?? string.Empty);
    }

    [RelayCommand]
    private async Task SeleccionarCreditoAsync(CreditoDto credito, CancellationToken ct)
    {
        await CargarDatosCompletosAsync(credito.Id, ct);
    }

    [RelayCommand]
    private void IrSolicitud()
    {
        _navigationStore.SolicitarNavegacion(Rutas.SolicitudCredito);
    }

    [RelayCommand]
    private void Cobrar()
    {
        if (Credito is null || !PuedeCobrar)
        {
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.CobroCredito, new CreditoParams(Credito.Id));
    }

    [RelayCommand]
    private void IrAprobacion()
    {
        if (Credito is null)
        {
            _navigationStore.SolicitarNavegacion(Rutas.AprobacionCredito);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.AprobacionCredito, new CreditoParams(Credito.Id));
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
        if (Credito is null)
        {
            _navigationStore.MostrarError("Consulte un crédito primero para generar su tabla de amortización.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var pdf = _reportes.TablaAmortizacionPdf(Credito);
            var ruta = await GuardadorReportes.GuardarYAbrirAsync(
                pdf, GuardadorReportes.NombreUnico($"tabla-{Credito.NumeroCredito}", "pdf"), ct);
            _navigationStore.MostrarExito($"Tabla de amortización exportada en:\n{ruta}", "Reporte Generado");
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al exportar PDF"), mensaje: "Generando tabla de amortización en PDF...", tragarCancelacion: false);
    }

    private async Task CargarCreditosDeSocioAsync(Guid socioId, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarCreditos(socioId), ct);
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
            var r = await _mediador.Send(new ObtenerCredito(creditoId), ct);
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

            var rSocio = await _mediador.Send(new ConsultarCliente(Credito.ClienteId), ct);
            if (rSocio.EsExitoso)
            {
                SocioTitular = rSocio.Valor;
            }

            if (ProductosCredito.Count == 0)
            {
                var rProd = await _mediador.Send(new ListarProductosCredito(SoloActivos: false), ct);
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
