using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Parámetro de navegación hacia las pantallas operativas del crédito.
/// </summary>
public sealed record CreditoParams(Guid CreditoId);

/// <summary>
/// Ficha del crédito: buscador, cabecera, tabla francesa, transacciones,
/// garantes/garantías y accesos a cobrar, aprobar, desembolsar y reestructurar.
/// </summary>
public sealed partial class CreditoFichaViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private readonly IServicioReportes _reportes = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Consultando crédito...";

    [ObservableProperty]
    private string _busquedaNumeroCredito = string.Empty;

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private ClienteDto? _clienteTitular;

    [ObservableProperty]
    private ProductoCreditoDto? _productoCredito;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CreditoDto> CreditosDelCliente { get; } = [];
    public ObservableCollection<CuotaDto> Cuotas { get; } = [];
    public ObservableCollection<GaranteDto> Garantes { get; } = [];
    public ObservableCollection<GarantiaDto> Garantias { get; } = [];
    public ObservableCollection<TransaccionDto> Transacciones { get; } = [];
    public ObservableCollection<ProductoCreditoDto> ProductosCredito { get; } = [];

    public string EncabezadoNombre => ClienteTitular?.NombreCompleto ?? (Credito is null ? string.Empty : $"Crédito {Credito.NumeroCredito}");
    public string EncabezadoInfo => Credito is null
        ? string.Empty
        : $"{ProductoCredito?.Nombre ?? "Crédito"} · Aprobado $ {Credito.MontoAprobado:N2} · Saldo $ {Credito.SaldoCapital:N2}";
    public string Iniciales
    {
        get
        {
            var nombre = ClienteTitular?.Nombres;
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return "CR";
            }

            var ap = ClienteTitular?.Apellidos;
            return nombre[..1].ToUpper() + (string.IsNullOrWhiteSpace(ap) ? string.Empty : ap[..1].ToUpper());
        }
    }

    public string BadgeKind => Credito?.Estado switch
    {
        "Activo" => "success",
        "Aprobado" => "active",
        "Solicitado" => "pending",
        "Rechazado" or "Anulado" => "cancelled",
        "Cancelado" => "success",
        _ => "active",
    };

    public bool PuedeCobrar => Credito != null && Credito.Estado == "Activo";
    public bool PuedeAprobar => Credito != null && Credito.Estado == "Solicitado";
    public bool PuedeDesembolsar => Credito != null && Credito.Estado == "Aprobado";
    public bool PuedeReestructurar => Credito != null && Credito.Estado == "Activo";

    public decimal? ProximaCuota => Credito?.Cuotas.FirstOrDefault(c => c.Estado == "Pendiente")?.Total;

    public CreditoFichaViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes)
    {
        _mediador = mediador;
        _sesion = sesion;
        _reportes = reportes;
    }

    public CreditoFichaViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<IServicioReportes>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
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

    partial void OnClienteTitularChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(Iniciales));
    }

    partial void OnProductoCreditoChanged(ProductoCreditoDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoInfo));
    }

    public void CargarPorId(Guid creditoId)
    {
        _ = CargarDatosCompletosAsync(creditoId, CancellationToken.None);
    }

    public void CargarPorSocio(Guid clienteId)
    {
        _ = CargarCreditosDeClienteAsync(clienteId, CancellationToken.None);
    }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaNumeroCredito))
        {
            _navigationStore?.ShowError("Ingrese un número de operación de crédito (ej: CRE-01-000001).");
            return;
        }

        try
        {
            Ocupado = true;
            var numero = BusquedaNumeroCredito.Trim();
            if (Credito != null && Credito.NumeroCredito.Equals(numero, StringComparison.OrdinalIgnoreCase))
            {
                await CargarDatosCompletosAsync(Credito.Id, ct);
                return;
            }

            var existente = CreditosDelCliente.FirstOrDefault(c => c.NumeroCredito.Equals(numero, StringComparison.OrdinalIgnoreCase));
            if (existente != null)
            {
                await CargarDatosCompletosAsync(existente.Id, ct);
                return;
            }

            _navigationStore?.ShowError($"No se encontró la operación '{numero}'. Utilice el botón 'Buscar por Socio' para consultar sus créditos.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        if (_navigationStore is null || _mediador is null)
        {
            return;
        }

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            async cliente => await CargarCreditosDeClienteAsync(cliente.Id, CancellationToken.None),
            ClienteTitular?.NumeroDocumento ?? string.Empty));
    }

    [RelayCommand]
    private async Task SeleccionarCreditoAsync(CreditoDto credito)
    {
        await CargarDatosCompletosAsync(credito.Id, CancellationToken.None);
    }

    [RelayCommand]
    private void IrSolicitud()
    {
        _navigationStore?.SolicitarNavegacion("SolicitudCredito");
    }

    [RelayCommand]
    private void Cobrar()
    {
        if (Credito is null)
        {
            return;
        }

        _navigationStore?.SolicitarNavegacion("CobroCredito", new CreditoParams(Credito.Id));
    }

    [RelayCommand]
    private void IrAprobacion()
    {
        if (Credito is null)
        {
            _navigationStore?.SolicitarNavegacion("AprobacionCredito");
            return;
        }

        _navigationStore?.SolicitarNavegacion("AprobacionCredito", new CreditoParams(Credito.Id));
    }

    [RelayCommand]
    private void IrCartera()
    {
        if (Credito is null)
        {
            _navigationStore?.SolicitarNavegacion("CarteraCredito");
            return;
        }

        _navigationStore?.SolicitarNavegacion("CarteraCredito", new CreditoParams(Credito.Id));
    }

    [RelayCommand]
    private async Task ExportarTablaPdfAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito primero para generar su tabla de amortización.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Generando tabla de amortización en PDF...";
            var pdf = _reportes.TablaAmortizacionPdf(Credito);
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "reportes");
            Directory.CreateDirectory(dir);
            var ruta = Path.Combine(dir, $"tabla-{Credito.NumeroCredito}-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
            await File.WriteAllBytesAsync(ruta, pdf, ct);
            _navigationStore?.ShowSuccess($"Tabla de amortización exportada en:\n{ruta}", "Reporte Generado");
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al exportar PDF: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarCreditosDeClienteAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarCreditos(clienteId), ct);
            if (!r.EsExitoso || r.Valor.Count == 0)
            {
                _navigationStore?.ShowError("El socio seleccionado no posee operaciones de crédito registradas.");
                return;
            }

            CreditosDelCliente.Clear();
            foreach (var c in r.Valor)
            {
                CreditosDelCliente.Add(c);
            }

            var principal = r.Valor.FirstOrDefault(c => c.Estado == "Activo") ?? r.Valor[0];
            await CargarDatosCompletosAsync(principal.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarDatosCompletosAsync(Guid creditoId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ObtenerCredito(creditoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Credito = r.Valor;
            BusquedaNumeroCredito = Credito.NumeroCredito;

            var rCliente = await _mediador.Send(new ConsultarCliente(Credito.ClienteId), ct);
            if (rCliente.EsExitoso)
            {
                ClienteTitular = rCliente.Valor;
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
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
