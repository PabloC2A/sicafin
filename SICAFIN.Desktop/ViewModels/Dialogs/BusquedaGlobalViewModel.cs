using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.Navigation.Routes;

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
    object? Parametro,
    string PalabrasClave = "");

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
    private readonly ObservadorSesion? _observadorSesion;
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
        new("Pantalla", "Lista de socios", "Socios · consulta", MaterialIconKind.AccountGroupOutline, Rutas.Socios, null, "cliente padrón buscar"),
        new("Pantalla", "Registrar socio", "Socios · registro", MaterialIconKind.AccountPlusOutline, Rutas.RegistrarSocio, null, "cliente nuevo crear"),
        new("Pantalla", "Solicitud de crédito", "Créditos · solicitud", MaterialIconKind.CreditCardPlusOutline, Rutas.SolicitudCredito, null, "préstamo nuevo financiamiento"),
        new("Pantalla", "Cobro de cuota", "Créditos · cobro", MaterialIconKind.CashCheck, Rutas.CobroCredito, null, "pago préstamo ventanilla"),
        new("Pantalla", "Aprobación de crédito", "Créditos · aprobación", MaterialIconKind.CheckDecagramOutline, Rutas.AprobacionCredito, null, "aprobar préstamo desembolso"),
        new("Pantalla", "Créditos y cobros", "Créditos · atrasos", MaterialIconKind.Finance, Rutas.CarteraCredito, null, "cartera mora préstamo cobranza"),
        new("Pantalla", "Abrir cuenta de ahorro", "Ahorros · apertura", MaterialIconKind.BookPlusOutline, Rutas.AperturaAhorro, null, "cuenta ahorro nueva libreta"),
        new("Pantalla", "Depositar", "Ahorros · ventanilla", MaterialIconKind.CashPlus, Rutas.DepositoAhorro, null, "depósito ingreso cuenta libreta"),
        new("Pantalla", "Retirar", "Ahorros · ventanilla", MaterialIconKind.CashMinus, Rutas.RetiroAhorro, null, "retiro egreso cuenta libreta"),
        new("Pantalla", "Turno de ventanilla", "Caja · operaciones", MaterialIconKind.CashRegister, Rutas.TurnoCaja, null, "cajero efectivo movimiento"),
        new("Pantalla", "Conteo de caja", "Caja · cierre", MaterialIconKind.Calculator, Rutas.ArqueoCaja, null, "arqueo efectivo cerrar turno"),
        new("Pantalla", "Movimientos contables", "Contabilidad · consulta", MaterialIconKind.BookSearchOutline, Rutas.LibroDiario, null, "libro diario asientos"),
        new("Pantalla", "Registro contable", "Contabilidad · registro", MaterialIconKind.BookPlusOutline, Rutas.AsientoManual, null, "asiento manual debe haber"),
        new("Pantalla", "Balance de comprobación", "Contabilidad · reporte", MaterialIconKind.ScaleBalance, Rutas.Balance, null, "saldos cuentas"),
        new("Pantalla", "Cuentas contables", "Contabilidad · lista oficial", MaterialIconKind.FileTreeOutline, Rutas.PlanCuentas, null, "plan catálogo cuenta"),
        new("Pantalla", "Productos", "Administración · crédito y ahorro", MaterialIconKind.PackageVariantClosed, Rutas.Productos, null, "configuración producto financiero"),
        new("Pantalla", "Usuarios del sistema", "Administración · seguridad", MaterialIconKind.AccountCogOutline, Rutas.UsuariosSistema, null, "cuentas acceso personal"),
        new("Pantalla", "Procesos registrados", "Administración · cierres y atrasos", MaterialIconKind.CogOutline, Rutas.CatalogosProcesos, null, "mora cierre diario mensual"),
    ];

    [ObservableProperty]
    private string _busqueda = string.Empty;

    public ObservableCollection<ResultadoBusqueda> Resultados { get; } = [];
    public IEnumerable<GrupoBusqueda> GruposResultados => Resultados
        .GroupBy(r => r.Grupo).Select(g => new GrupoBusqueda(g.Key == "Socio" ? "Socios encontrados" : "Pantallas y acciones", g.ToArray()));
    [ObservableProperty]
    private IReadOnlyList<ResultadoBusqueda> _accesosRapidos = [];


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
        _observadorSesion = sesion is null ? null : new ObservadorSesion(sesion, CambiarSesion);
        ActualizarAccesos();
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
        if (texto.Trim().Length < 2 || TokenVida.IsCancellationRequested) return;
        var revision = ++_revisionBusqueda;
        var versionSesion = _sesion?.Version;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var token = linked.Token;
        bool Vigente() => !token.IsCancellationRequested && revision == _revisionBusqueda && versionSesion == _sesion?.Version;
        ErrorBusqueda = string.Empty;
        var terminoNormalizado = Normalizar(texto);
        var resultados = Pantallas
            .Where(p => PuedeAbrir(p.RouteKey) && Coincide(p, terminoNormalizado))
            .ToList();
        await EjecutarOperacionAsync(async () =>
        {
            try
            {
                if (PuedeAbrir(Rutas.FichaSocio))
                {
                    var socios = await _mediador.Send(new ListarClientes(Busqueda: texto, TamanoPagina: 8), token);
                    if (!Vigente()) return;
                    if (socios.EsExitoso)
                    {
                        foreach (var socio in socios.Valor.Items)
                            resultados.Add(new ResultadoBusqueda("Socio", socio.NombreCompleto,
                                $"{socio.NumeroCliente} · {socio.NumeroDocumento} · {socio.Estado}",
                                MaterialIconKind.AccountOutline, Rutas.FichaSocio, socio.Id));
                    }
                    else ErrorBusqueda = "No se pudieron consultar los socios. Intenta buscar de nuevo. Los accesos a pantallas siguen disponibles.";
                }
            }
            catch (OperationCanceledException) when (!Vigente()) { return; }
            catch (Exception ex)
            {
                if (!Vigente()) return;
                _navigationStore.RegistrarErrorInesperado(ex, "Búsqueda global");
                ErrorBusqueda = "No se pudieron consultar los socios. Intenta buscar de nuevo. Los accesos a pantallas siguen disponibles.";
            }
            if (!Vigente()) return;
            Resultados.Clear();
            foreach (var resultado in resultados.Take(15)) Resultados.Add(resultado);
            OnPropertyChanged(nameof(SinResultados));
        }, _ =>
        {
            if (Vigente())
                ErrorBusqueda = "No se pudieron consultar los socios. Intenta buscar de nuevo.";
        }, sigueVigente: Vigente);
    }

    protected override void AlActivar()
    {
        _observadorSesion?.Iniciar();
        ActualizarAccesos();
    }

    protected override void AlDesactivar()
    {
        _observadorSesion?.Detener();
        LimpiarBusqueda();
        AccesosRapidos = [];
    }

    private void CambiarSesion()
    {
        LimpiarBusqueda();
        ActualizarAccesos();
    }

    private void LimpiarBusqueda()
    {
        ++_revisionBusqueda;
        _busquedaCts?.Cancel();
        EsperandoBusqueda = false;
        Resultados.Clear();
        ErrorBusqueda = string.Empty;
        FinalizarOperacionCancelada();
    }

    private void ActualizarAccesos() => AccesosRapidos = Pantallas.Where(p => PuedeAbrir(p.RouteKey) &&
        p.RouteKey is Rutas.Socios or Rutas.SolicitudCredito or Rutas.CobroCredito or Rutas.TurnoCaja).ToArray();

    private bool PuedeAbrir(string ruta) => !TokenVida.IsCancellationRequested && (_sesion is null ||
        (_sesion.Autenticado && PermisosPorRuta.PuedeNavegar(ruta, _sesion.Tiene)));

    private static bool Coincide(ResultadoBusqueda pantalla, string terminoNormalizado)
        => Normalizar($"{pantalla.Titulo} {pantalla.Detalle} {pantalla.PalabrasClave}")
            .Contains(terminoNormalizado, StringComparison.OrdinalIgnoreCase);

    private static string Normalizar(string texto)
    {
        var descompuesto = texto.Trim().Normalize(NormalizationForm.FormD);
        var resultado = new StringBuilder(descompuesto.Length);
        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
                resultado.Append(char.ToLowerInvariant(caracter));
        }

        return resultado.ToString().Normalize(NormalizationForm.FormC);
    }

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
