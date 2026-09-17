using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

/// <summary>
/// Resultado del buscador global: socio encontrado o pantalla por nombre.
/// </summary>
public sealed record ResultadoBusqueda(
    string Grupo,
    string Titulo,
    string Detalle,
    MaterialIconKind Icono,
    string RouteKey,
    object? Parametro);

/// <summary>
/// Buscador global estilo spotlight (equivale al search-tool de Mifos):
/// socios por texto (única búsqueda por texto del backend) + accesos
/// a pantallas por nombre. Enter o lupa busca, clic navega y cierra.
/// </summary>
public sealed partial class GlobalSearchViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;
    private CancellationTokenSource? _busquedaCts;

    private static readonly ResultadoBusqueda[] Pantallas =
    [
        new("Pantalla", "Padrón de socios", "Socios · consulta", MaterialIconKind.AccountGroupOutline, "Socios", null),
        new("Pantalla", "Registrar socio", "Socios · alta", MaterialIconKind.AccountPlusOutline, "RegistrarSocio", null),
        new("Pantalla", "Solicitud de crédito", "Préstamos · ingreso", MaterialIconKind.CreditCardPlusOutline, "SolicitudCredito", null),
        new("Pantalla", "Cobro de cuota", "Préstamos · ventanilla", MaterialIconKind.CashCheck, "CobroCredito", null),
        new("Pantalla", "Aprobación de crédito", "Préstamos · gerencia", MaterialIconKind.CheckDecagramOutline, "AprobacionCredito", null),
        new("Pantalla", "Cartera y cobranza", "Préstamos · mora", MaterialIconKind.Finance, "CarteraCredito", null),
        new("Pantalla", "Apertura de libreta", "Ahorros · alta", MaterialIconKind.BookPlusOutline, "AperturaAhorro", null),
        new("Pantalla", "Depósito de ahorro", "Ahorros · ventanilla", MaterialIconKind.CashPlus, "DepositoAhorro", null),
        new("Pantalla", "Retiro de ahorro", "Ahorros · ventanilla", MaterialIconKind.CashMinus, "RetiroAhorro", null),
        new("Pantalla", "Turno de ventanilla", "Caja · operaciones", MaterialIconKind.CashRegister, "TurnoCaja", null),
        new("Pantalla", "Arqueo de caja", "Caja · cierre", MaterialIconKind.Calculator, "ArqueoCaja", null),
        new("Pantalla", "Libro diario", "Contabilidad · consulta", MaterialIconKind.BookSearchOutline, "LibroDiario", null),
        new("Pantalla", "Asiento manual", "Contabilidad · registro", MaterialIconKind.BookPlusOutline, "AsientoManual", null),
        new("Pantalla", "Balance de comprobación", "Contabilidad · reporte", MaterialIconKind.ScaleBalance, "Balance", null),
        new("Pantalla", "Plan de cuentas", "Contabilidad · SEPS", MaterialIconKind.FileTreeOutline, "PlanCuentas", null),
        new("Pantalla", "Productos", "Admin · catálogo", MaterialIconKind.PackageVariantClosed, "Productos", null),
        new("Pantalla", "Usuarios del sistema", "Admin · seguridad", MaterialIconKind.AccountCogOutline, "UsuariosSistema", null),
        new("Pantalla", "Procesos programados", "Admin · cierre y mora", MaterialIconKind.CogOutline, "CatalogosProcesos", null),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Buscando...";

    [ObservableProperty]
    private string _busqueda = string.Empty;

    public ObservableCollection<ResultadoBusqueda> Resultados { get; } = [];

    public bool SinResultados => !Ocupado && Resultados.Count == 0 && Busqueda.Trim().Length >= 2;

    public GlobalSearchViewModel(IMediator mediador, NavigationStore navigationStore)
    {
        _mediador = mediador;
        _navigationStore = navigationStore;
    }

    partial void OnBusquedaChanged(string value)
    {
        _busquedaCts?.Cancel();
        if (value.Trim().Length < 2)
        {
            Resultados.Clear();
            OnPropertyChanged(nameof(SinResultados));
            return;
        }

        var cts = new CancellationTokenSource();
        _busquedaCts = cts;
        _ = BuscarAsync(value.Trim(), cts.Token);
    }

    partial void OnOcupadoChanged(bool value) => OnPropertyChanged(nameof(SinResultados));

    [RelayCommand]
    private async Task BuscarAsync(string texto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return;

        try
        {
            Ocupado = true;
            var resultados = Pantallas
                .Where(p => p.Titulo.Contains(texto, StringComparison.OrdinalIgnoreCase)
                    || p.Detalle.Contains(texto, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var socios = await _mediador.Send(new ListarClientes(Busqueda: texto, TamanoPagina: 8), ct);
            if (socios.EsExitoso)
            {
                foreach (var s in socios.Valor.Items)
                {
                    resultados.Add(new ResultadoBusqueda(
                        "Socio",
                        s.NombreCompleto,
                        $"{s.NumeroCliente} · {s.NumeroDocumento} · {s.Estado}",
                        MaterialIconKind.AccountOutline,
                        "FichaSocio",
                        s.Id));
                }
            }

            if (!ct.IsCancellationRequested)
            {
                Resultados.Clear();
                foreach (var r in resultados.Take(15))
                    Resultados.Add(r);
                OnPropertyChanged(nameof(SinResultados));
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Elegir(ResultadoBusqueda? resultado)
    {
        if (resultado is null)
            return;

        _navigationStore.CloseModal();
        _navigationStore.SolicitarNavegacion(resultado.RouteKey, resultado.Parametro);
    }

    [RelayCommand]
    private void Cerrar()
    {
        _navigationStore.CloseModal();
    }
}
