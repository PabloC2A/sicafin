using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

/// <summary>
/// Resultado del buscador global: socio encontrado o pantalla por nombre.
/// </summary>
public sealed record GrupoBusqueda(string Nombre, IReadOnlyList<ResultadoBusqueda> Items);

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
public sealed partial class BusquedaGlobalViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;
    private readonly SesionActual? _sesion;
    private CancellationTokenSource? _busquedaCts;
    private int _revisionBusqueda;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinResultados))]
    [NotifyPropertyChangedFor(nameof(HayErrorBusqueda))]
    private string _errorBusqueda = string.Empty;

    public bool HayErrorBusqueda => !string.IsNullOrWhiteSpace(ErrorBusqueda);
    public bool MostrarAyudaBusqueda => Busqueda.Trim().Length < 2;

    private static readonly ResultadoBusqueda[] Pantallas =
    [
        new("Pantalla", "Lista de socios", "Socios · consulta", MaterialIconKind.AccountGroupOutline, "Socios", null),
        new("Pantalla", "Registrar socio", "Socios · registro", MaterialIconKind.AccountPlusOutline, "RegistrarSocio", null),
        new("Pantalla", "Solicitud de crédito", "Créditos · solicitud", MaterialIconKind.CreditCardPlusOutline, "SolicitudCredito", null),
        new("Pantalla", "Cobro de cuota", "Créditos · cobro", MaterialIconKind.CashCheck, "CobroCredito", null),
        new("Pantalla", "Aprobación de crédito", "Créditos · aprobación", MaterialIconKind.CheckDecagramOutline, "AprobacionCredito", null),
        new("Pantalla", "Créditos y cobros", "Créditos · atrasos", MaterialIconKind.Finance, "CarteraCredito", null),
        new("Pantalla", "Apertura de libreta", "Ahorros · apertura", MaterialIconKind.BookPlusOutline, "AperturaAhorro", null),
        new("Pantalla", "Depositar", "Ahorros · ventanilla", MaterialIconKind.CashPlus, "DepositoAhorro", null),
        new("Pantalla", "Retirar", "Ahorros · ventanilla", MaterialIconKind.CashMinus, "RetiroAhorro", null),
        new("Pantalla", "Turno de ventanilla", "Caja · operaciones", MaterialIconKind.CashRegister, "TurnoCaja", null),
        new("Pantalla", "Conteo de caja", "Caja · cierre", MaterialIconKind.Calculator, "ArqueoCaja", null),
        new("Pantalla", "Movimientos contables", "Contabilidad · consulta", MaterialIconKind.BookSearchOutline, "LibroDiario", null),
        new("Pantalla", "Registro contable", "Contabilidad · registro", MaterialIconKind.BookPlusOutline, "AsientoManual", null),
        new("Pantalla", "Balance de comprobación", "Contabilidad · reporte", MaterialIconKind.ScaleBalance, "Balance", null),
        new("Pantalla", "Cuentas contables", "Contabilidad · lista oficial", MaterialIconKind.FileTreeOutline, "PlanCuentas", null),
        new("Pantalla", "Productos", "Admin · tipos de crédito y ahorro", MaterialIconKind.PackageVariantClosed, "Productos", null),
        new("Pantalla", "Usuarios del sistema", "Admin · seguridad", MaterialIconKind.AccountCogOutline, "UsuariosSistema", null),
        new("Pantalla", "Procesos automáticos", "Admin · cierres y atrasos", MaterialIconKind.CogOutline, "CatalogosProcesos", null),
    ];

    [ObservableProperty]
    private string _busqueda = string.Empty;

    public ObservableCollection<ResultadoBusqueda> Resultados { get; } = [];
    public IEnumerable<GrupoBusqueda> GruposResultados => Resultados
        .GroupBy(r => r.Grupo).Select(g => new GrupoBusqueda(g.Key == "Socio" ? "Socios encontrados" : "Pantallas y acciones", g.ToArray()));
    public IReadOnlyList<ResultadoBusqueda> AccesosRapidos { get; }


    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BusquedaEnCurso))]
    [NotifyPropertyChangedFor(nameof(SinResultados))]
    private bool _esperandoBusqueda;

    public bool BusquedaEnCurso => IsBusy || EsperandoBusqueda;

    public bool SinResultados => !BusquedaEnCurso && !HayErrorBusqueda && Resultados.Count == 0 && Busqueda.Trim().Length >= 2;

    public BusquedaGlobalViewModel(IMediator mediador, NavigationStore navigationStore, SesionActual? sesion = null)
    {
        BusyMessage = "Buscando...";
        _mediador = mediador;
        _navigationStore = navigationStore;
        _sesion = sesion;
        AccesosRapidos = Pantallas.Where(p => PuedeAbrir(p.RouteKey) &&
            p.RouteKey is "Socios" or "SolicitudCredito" or "CobroCredito" or "TurnoCaja").ToArray();
        Resultados.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(GruposResultados));
            OnPropertyChanged(nameof(SinResultados));
        };
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Ocupado))
            {
                OnPropertyChanged(nameof(SinResultados));
                OnPropertyChanged(nameof(BusquedaEnCurso));
            }
        };
    }

    partial void OnBusquedaChanged(string value)
    {
        _busquedaCts?.Cancel();
        _revisionBusqueda++;
        ErrorBusqueda = string.Empty;
        EsperandoBusqueda = value.Trim().Length >= 2;
        Resultados.Clear();
        OnPropertyChanged(nameof(SinResultados));
        OnPropertyChanged(nameof(MostrarAyudaBusqueda));
        if (value.Trim().Length < 2)
        {
            FinalizarOperacionCancelada();
            Resultados.Clear();
            OnPropertyChanged(nameof(SinResultados));
            return;
        }

        var cts = new CancellationTokenSource();
        _busquedaCts = cts;
        _ = BuscarConEsperaAsync(value.Trim(), cts);
    }

    private async Task BuscarConEsperaAsync(string texto, CancellationTokenSource espera)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(espera.Token, TokenVida);
        try
        {
            await Task.Delay(350, linked.Token);
            linked.Token.ThrowIfCancellationRequested();
            EsperandoBusqueda = false;
            await BuscarAsync(texto, linked.Token);
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_busquedaCts, espera)) _busquedaCts = null;
            espera.Dispose();
        }
    }

    [RelayCommand]
    private async Task BuscarAsync(string texto, CancellationToken ct)
    {
        if (texto.Trim().Length < 2) return;
        var revision = ++_revisionBusqueda;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var token = linked.Token;
        ErrorBusqueda = string.Empty;
        var resultados = Pantallas
            .Where(p => PuedeAbrir(p.RouteKey) && (p.Titulo.Contains(texto, StringComparison.OrdinalIgnoreCase)
                || p.Detalle.Contains(texto, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        await EjecutarOperacionAsync(async () =>
        {
            try
            {
                if (PuedeAbrir("FichaSocio"))
                {
                    var socios = await _mediador.Send(new ListarClientes(Busqueda: texto, TamanoPagina: 8), token);
                    if (token.IsCancellationRequested || revision != _revisionBusqueda) return;
                    if (socios.EsExitoso)
                    {
                        foreach (var socio in socios.Valor.Items)
                            resultados.Add(new ResultadoBusqueda("Socio", socio.NombreCompleto,
                                $"{socio.NumeroCliente} · {socio.NumeroDocumento} · {socio.Estado}",
                                MaterialIconKind.AccountOutline, "FichaSocio", socio.Id));
                    }
                    else ErrorBusqueda = "No se pudieron consultar los socios. Intenta buscar de nuevo. Los accesos a pantallas siguen disponibles.";
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                if (revision != _revisionBusqueda || token.IsCancellationRequested) return;
                _navigationStore.RegistrarErrorInesperado(ex, "Búsqueda global");
                ErrorBusqueda = "No se pudieron consultar los socios. Intenta buscar de nuevo. Los accesos a pantallas siguen disponibles.";
            }
            if (token.IsCancellationRequested || revision != _revisionBusqueda) return;
            Resultados.Clear();
            foreach (var resultado in resultados.Take(15)) Resultados.Add(resultado);
            OnPropertyChanged(nameof(SinResultados));
        }, _ =>
        {
            if (revision == _revisionBusqueda && !token.IsCancellationRequested)
                ErrorBusqueda = "No se pudieron consultar los socios. Intenta buscar de nuevo.";
        }, sigueVigente: () => revision == _revisionBusqueda);
    }

    private bool PuedeAbrir(string ruta) => _sesion is null || PermisosPorRuta.PuedeNavegar(ruta, _sesion.Tiene);

    [RelayCommand]
    private void Cerrar() => _navigationStore.CloseModal();

    [RelayCommand]
    private void Elegir(ResultadoBusqueda? resultado)
    {
        if (resultado is null || !PuedeAbrir(resultado.RouteKey))
            return;

        _navigationStore.CloseModal();
        _navigationStore.SolicitarNavegacion(resultado.RouteKey, resultado.Parametro);
    }
}
