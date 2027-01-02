using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using Material.Icons;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>Resultado navegable del buscador global.</summary>
public sealed record ResultadoBusquedaGlobal(
    string Grupo, string Titulo, string Detalle, MaterialIconKind Icono,
    IPantalla? Pantalla = null, OpcionBusquedaSocio? Socio = null,
    FilaListadoCredito? Credito = null, FilaCuentaAhorroPadron? Cuenta = null)
{
    public string Subtitulo => $"{Grupo} · {Detalle}";
}

/// <summary>Busca en las pantallas autorizadas y en los listados permitidos de la sesión.</summary>
public sealed partial class BusquedaGlobalViewModel : ObservableObject, IDisposable
{
    private readonly CanalServicio _canal;
    private readonly ContextoSesionCliente _sesion;
    private readonly IReadOnlyList<IPantalla> _pantallas;
    private readonly Action<ResultadoBusquedaGlobal> _elegir;
    private readonly Action? _cerrar;
    private readonly DebouncerConsulta _debounce;
    private readonly Lock _bloqueoConsulta = new();
    private CancellationTokenSource? _consulta;
    private int _revision;
    private bool _liberado;

    public BusquedaGlobalViewModel(CanalServicio canal, ContextoSesionCliente sesion,
        IReadOnlyList<IPantalla> pantallas, Action<ResultadoBusquedaGlobal> elegir, Action? cerrar = null)
    {
        _canal = canal;
        _sesion = sesion;
        _pantallas = pantallas;
        _elegir = elegir;
        _cerrar = cerrar;
        _debounce = new DebouncerConsulta(canal.Reloj);
        Resultados = AccesosRapidos();
    }

    [ObservableProperty] public partial string Consulta { get; set; } = string.Empty;
    [ObservableProperty] public partial IReadOnlyList<ResultadoBusquedaGlobal> Resultados { get; private set; }
    [ObservableProperty] public partial bool Buscando { get; private set; }

    public bool MostrarGuia => Consulta.Trim().Length < 2;
    public bool SinResultados => !Buscando && Resultados.Count == 0;

    partial void OnConsultaChanged(string value)
    {
        int revisionProgramada;
        CancellationTokenSource? anterior;
        lock (_bloqueoConsulta)
        {
            if (_liberado)
            {
                return;
            }

            revisionProgramada = ++_revision;
            anterior = _consulta;
            _consulta = null;
        }

        _debounce.Cancelar();
        CancelarSeguro(anterior);
        Buscando = false;
        OnPropertyChanged(nameof(MostrarGuia));
        var texto = value.Trim();
        if (texto.Length < 2)
        {
            Resultados = AccesosRapidos();
            OnPropertyChanged(nameof(SinResultados));
            return;
        }

        Resultados = BuscarPantallas(texto);
        Buscando = true;
        OnPropertyChanged(nameof(SinResultados));
        _debounce.Programar(() => BuscarAsync(texto, revisionProgramada));
    }

    partial void OnResultadosChanged(IReadOnlyList<ResultadoBusquedaGlobal> value) =>
        OnPropertyChanged(nameof(SinResultados));

    partial void OnBuscandoChanged(bool value) => OnPropertyChanged(nameof(SinResultados));

    [RelayCommand]
    private void Cerrar() => _cerrar?.Invoke();

    [RelayCommand]
    private void Elegir(ResultadoBusquedaGlobal? resultado)
    {
        bool liberado;
        lock (_bloqueoConsulta)
        {
            liberado = _liberado;
        }

        if (!liberado && resultado is not null && Resultados.Contains(resultado))
        {
            _elegir(resultado);
        }
    }

    private static bool ContieneIgnorandoAcentos(string texto, string termino) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            texto,
            termino,
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private static string Sinonimos(IPantalla pantalla) => pantalla switch
    {
        PantallaSociosViewModel or PantallaFichaSocioViewModel => "cliente persona padrón socio",
        PantallaListadoCreditoViewModel or PantallaSolicitudCreditoViewModel => "préstamo financiamiento crédito",
        PantallaAperturaAhorroViewModel => "libreta cuenta ahorro",
        PantallaTurnosCajaViewModel => "arqueo caja turnos",
        PantallaAsientosContablesViewModel => "asiento diario contabilidad",
        _ => string.Empty
    };

    private static bool EsPantallaNavegableEnMenu(IPantalla pantalla) =>
        RegistroDescriptoresPantallas.Obtener(pantalla.GetType())?.ModuloMenu is not (null or ModuloMenuSuperior.Ninguno);

    private IReadOnlyList<ResultadoBusquedaGlobal> AccesosRapidos() =>
        [.. RegistroDescriptoresPantallas.AccesosRapidos
            .Select(d => _pantallas.FirstOrDefault(p => p.GetType() == d.TipoPantalla))
            .OfType<IPantalla>()
            .Concat(_pantallas.Where(EsPantallaNavegableEnMenu))
            .Distinct().Where(p => RegistroDescriptoresPantallas.PuedeAcceder(p, _sesion))
            .Take(4).Select(ResultadoPantalla)];

    private IReadOnlyList<ResultadoBusquedaGlobal> BuscarPantallas(string texto)
    {
        var palabras = texto.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. _pantallas
            .Where(EsPantallaNavegableEnMenu)
            .Where(p => RegistroDescriptoresPantallas.PuedeAcceder(p, _sesion))
            .Where(p =>
            {
                var objetivo = $"{p.Titulo} {p.Modulo} {Sinonimos(p)}";
                return palabras.All(palabra => ContieneIgnorandoAcentos(objetivo, palabra));
            })
            .Select(ResultadoPantalla)];
    }

    private static ResultadoBusquedaGlobal ResultadoPantalla(IPantalla pantalla) =>
        new("Pantallas y acciones", pantalla.Titulo, pantalla.Modulo,
            RegistroDescriptoresPantallas.ObtenerIcono(pantalla.GetType()), Pantalla: pantalla);

    private bool PuedeBuscarSocios() =>
        _sesion.TieneAccesoOperativoOLectura([CatalogoPermisos.RegistrarPersona]);

    private bool PuedeBuscarCreditos() =>
        _sesion.TieneAccesoOperativoOLectura([
            CatalogoPermisos.RecibirSolicitudDeCredito,
            CatalogoPermisos.CompletarExpedienteDeCredito,
            CatalogoPermisos.ResolverSolicitudEnComite,
            CatalogoPermisos.ConcederCredito,
            CatalogoPermisos.DesembolsarCredito,
            CatalogoPermisos.CobrarCuotaDeCredito,
            CatalogoPermisos.AnalizarCapacidadDePago,
            CatalogoPermisos.CobranzaLectura,
        ]);

    private bool PuedeBuscarCuentas() =>
        _sesion.TieneAccesoOperativoOLectura([CatalogoPermisos.AbrirCuentaDeAhorro])
        || _sesion.TieneAlgunaCapacidad([
            CatalogoPermisos.DepositarAhorro,
            CatalogoPermisos.RetirarAhorro,
            CatalogoPermisos.TransferirEntreCuentas,
            CatalogoPermisos.AplicarOrdenJudicialAUnaCuenta,
        ]);

    private async Task BuscarAsync(string texto, int revisionProgramada)
    {
        var cts = new CancellationTokenSource();
        CancellationTokenSource? anterior;
        lock (_bloqueoConsulta)
        {
            if (_liberado || revisionProgramada != _revision)
            {
                cts.Dispose();
                return;
            }

            anterior = _consulta;
            _consulta = cts;
        }

        CancelarSeguro(anterior);
        try
        {
            var locales = BuscarPantallas(texto);
            var socios = ConsultarSociosAsync(texto, cts.Token);
            var creditos = ConsultarCreditosAsync(texto, cts.Token);
            var cuentas = ConsultarCuentasAsync(texto, cts.Token);
            await Task.WhenAll(socios, creditos, cuentas);
            bool sigueVigente;
            lock (_bloqueoConsulta)
            {
                sigueVigente = !_liberado && revisionProgramada == _revision && !cts.IsCancellationRequested;
            }

            if (sigueVigente)
            {
                Resultados = [.. locales, .. await socios, .. await creditos, .. await cuentas];
            }
        }
        finally
        {
            bool actualizarBuscando;
            lock (_bloqueoConsulta)
            {
                if (ReferenceEquals(_consulta, cts))
                {
                    _consulta = null;
                }

                actualizarBuscando = !_liberado && revisionProgramada == _revision;
            }

            cts.Dispose();
            if (actualizarBuscando)
            {
                Buscando = false;
            }
        }
    }

    private async Task<ResultadoBusquedaGlobal[]> ConsultarSociosAsync(string texto, CancellationToken ct)
    {
        if (!PuedeBuscarSocios())
        {
            return [];
        }
        try
        {
            using var llamada = _canal.ClienteConSesionFijada<ServicioSocios.ServicioSociosClient>()
                .ListarPadronSociosAsync(new ListarPadronSociosSolicitud { Busqueda = texto, Pagina = 1, TamanoPagina = 5 },
                    deadline: _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(5)), cancellationToken: ct);
            var r = await llamada.ResponseAsync;
            return r.Exito ? [.. r.Socios.Take(5).Select(OpcionBusquedaSocio.DesdePadron)
                .Select(s => new ResultadoBusquedaGlobal("Socios", s.NombreCompleto, s.NumeroSocio,
                    MaterialIconKind.AccountMultipleOutline, Socio: s))] : [];
        }
        catch (RpcException) { return []; }
        catch (OperationCanceledException) { return []; }
        catch (ObjectDisposedException) { return []; }
        catch (InvalidOperationException) { return []; }
    }

    private async Task<ResultadoBusquedaGlobal[]> ConsultarCreditosAsync(string texto, CancellationToken ct)
    {
        if (!PuedeBuscarCreditos())
        {
            return [];
        }
        try
        {
            using var llamada = _canal.ClienteConSesionFijada<ServicioCredito.ServicioCreditoClient>()
                .ListarCreditoYSolicitudesAsync(new ListarCreditoYSolicitudesSolicitud { Busqueda = texto, Pagina = 1, TamanoPagina = 5 },
                    deadline: _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(5)), cancellationToken: ct);
            var r = await llamada.ResponseAsync;
            return r.Exito ? [.. r.Filas.Take(5).Select(f => new ResultadoBusquedaGlobal("Créditos",
                f.NombreSocio, f.NumeroOperacion, MaterialIconKind.Finance,
                Credito: new FilaListadoCredito(f.CreditoId, f.SolicitudId, f.NumeroOperacion, f.NombreSocio,
                    f.IdentificacionEnmascarada, f.Estado, f.MontoCentavos)))] : [];
        }
        catch (RpcException) { return []; }
        catch (OperationCanceledException) { return []; }
        catch (ObjectDisposedException) { return []; }
        catch (InvalidOperationException) { return []; }
    }

    private async Task<ResultadoBusquedaGlobal[]> ConsultarCuentasAsync(string texto, CancellationToken ct)
    {
        if (!PuedeBuscarCuentas())
        {
            return [];
        }
        try
        {
            using var llamada = _canal.ClienteConSesionFijada<ServicioSocios.ServicioSociosClient>()
                .ListarCuentasAhorroAsync(new ListarCuentasAhorroSolicitud { Busqueda = texto, Pagina = 1, TamanoPagina = 5 },
                    deadline: _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(5)), cancellationToken: ct);
            var r = await llamada.ResponseAsync;
            return r.Exito ? [.. r.Cuentas.Take(5).Select(c => new ResultadoBusquedaGlobal("Cuentas de ahorro",
                c.NumeroCuenta, c.TitularNombre, MaterialIconKind.PiggyBankOutline,
                Cuenta: new FilaCuentaAhorroPadron(c.CuentaAhorroId, c.NumeroCuenta, c.SocioId,
                    c.TitularNombre, c.ProductoNombre, string.Empty, c.Estado, c.FechaApertura)))] : [];
        }
        catch (RpcException) { return []; }
        catch (OperationCanceledException) { return []; }
        catch (ObjectDisposedException) { return []; }
        catch (InvalidOperationException) { return []; }
    }

    private static void CancelarSeguro(CancellationTokenSource? cts)
    {
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // La consulta anterior ya finalizó y liberó su origen de cancelación.
        }
    }

    public void Dispose()
    {
        CancellationTokenSource? anterior;
        lock (_bloqueoConsulta)
        {
            if (_liberado)
            {
                return;
            }

            _liberado = true;
            ++_revision;
            anterior = _consulta;
            _consulta = null;
        }

        _debounce.Dispose();
        CancelarSeguro(anterior);
    }
}
