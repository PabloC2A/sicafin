using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Destino de consulta contextual desde la cartera.</summary>
public enum DestinoListadoCredito { Expediente, Comite, Desembolso, CobrarCuota }

public sealed record EstadoListadoCredito(string Codigo, string Etiqueta, string Tipo)
{
    public static IReadOnlyList<EstadoListadoCredito> Creditos { get; } =
    [
        new("VIGENTE", "Vigente", "activa"), new("CONCEDIDO", "Concedido", "aprobada"),
        new("CANCELADO", "Cancelado", "inactiva"), new("CASTIGADO", "Castigado", "rechazada"), new("", "Todos", "neutral")
    ];
    public static IReadOnlyList<EstadoListadoCredito> Solicitudes { get; } =
    [
        new("", "Todos", "neutral"), new("INGRESADA", "Ingresada", "neutral"),
        new("EN_ANALISIS", "En análisis", "pendiente"), new("APROBADA", "Aprobada", "aprobada"),
        new("NEGADA", "Negada", "rechazada"), new("DESISTIDA", "Desistida", "inactiva")
    ];

    public static EstadoListadoCredito DesdeCodigo(string codigo) =>
        Creditos.Concat(Solicitudes).FirstOrDefault(e => e.Codigo == codigo) ?? (codigo switch { "ANULADO" => new("ANULADO", "Anulado", "inactiva"), "DESEMBOLSADO" => new("DESEMBOLSADO", "Desembolsado", "aprobada"), _ => new("", "Sin estado", "neutral") });

    public static EstadoListadoCredito DesdeCodigo(EstadoSolicitudCreditoContrato estado) => DesdeCodigo(estado switch
    {
        EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoIngresada => "INGRESADA",
        EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoEnAnalisis => "EN_ANALISIS",
        EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoAprobada => "APROBADA",
        EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoNegada => "NEGADA",
        EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoDesistida => "DESISTIDA",
        _ => "DESCONOCIDO"
    });

    public static string EtiquetaExpediente(EstadoExpedienteCreditoContrato estado) => estado switch
    {
        EstadoExpedienteCreditoContrato.EstadoExpedienteCreditoCompleto => "Completo",
        EstadoExpedienteCreditoContrato.EstadoExpedienteCreditoIncompleto => "Incompleto",
        _ => "Sin estado"
    };

    public static string EtiquetaRecomendacion(RecomendacionAnalisisContrato valor) => valor switch
    {
        RecomendacionAnalisisContrato.RecomendacionAnalisisAprobar => "Aprobar",
        RecomendacionAnalisisContrato.RecomendacionAnalisisNegar => "Negar",
        RecomendacionAnalisisContrato.RecomendacionAnalisisAprobarConCondiciones => "Aprobar con condiciones",
        _ => "Sin recomendación"
    };

    public static string EtiquetaCanal(CanalDesembolsoContrato valor) => valor switch
    {
        CanalDesembolsoContrato.CanalDesembolsoCuentaAhorro => "Cuenta de ahorro",
        CanalDesembolsoContrato.CanalDesembolsoOrdenPago => "Orden de pago",
        CanalDesembolsoContrato.CanalDesembolsoEfectivo => "Efectivo",
        _ => "Sin especificar"
    };
}

public sealed record ConteoListadoCredito(string Etiqueta, string Valor);

/// <summary>Fila de consulta de cartera o solicitudes.</summary>
public sealed record FilaListadoCredito(string CreditoId, string SolicitudId, string NumeroOperacion,
    string NombreSocio, string IdentificacionEnmascarada, string Estado, long MontoCentavos)
{
    public string Referencia => !string.IsNullOrWhiteSpace(NumeroOperacion) && !Guid.TryParse(NumeroOperacion, out _)
        ? NumeroOperacion : TieneSolicitud ? $"Solicitud · {FormatosOperativos.ReferenciaCortaUuid(SolicitudId)}" : "—";
    public string EtiquetaEstado => EstadoListadoCredito.DesdeCodigo(Estado).Etiqueta;
    public string TipoEstado => EstadoListadoCredito.DesdeCodigo(Estado).Tipo;
    public string Monto => FormatosOperativos.FormatearDolares(MontoCentavos);
    public bool TieneSolicitud => Guid.TryParse(SolicitudId, out _);
    public bool TieneCredito => Guid.TryParse(CreditoId, out _);
}

/// <summary>Consulta paginada de créditos y solicitudes sin operaciones de escritura.</summary>
public sealed partial class PantallaListadoCreditoViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla, IPaginable
{
    private const int TamanoPagina = PaginadorLista<FilaListadoCredito>.TamanoPaginaPredeterminado;
    private readonly DebouncerConsulta _debounceBusqueda = new(canal.Reloj);
    private int _consulta;
    private CancellationTokenSource? _consultaCts;
    public string Titulo => "Listado de créditos";
    public string Modulo => "Créditos";
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.RecibirSolicitudDeCredito, CatalogoPermisos.CompletarExpedienteDeCredito,
        CatalogoPermisos.ResolverSolicitudEnComite, CatalogoPermisos.ConcederCredito, CatalogoPermisos.DesembolsarCredito, CatalogoPermisos.CobrarCuotaDeCredito, CatalogoPermisos.AnalizarCapacidadDePago, CatalogoPermisos.CobranzaLectura
    ];

    [ObservableProperty] public partial bool PuedeExpediente { get; private set; }
    [ObservableProperty] public partial bool PuedeComite { get; private set; }
    [ObservableProperty] public partial bool PuedeDesembolso { get; private set; }
    [ObservableProperty] public partial bool PuedeCobrarCuota { get; private set; }
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        PuedeExpediente = sesion.TieneCapacidad(CatalogoPermisos.CompletarExpedienteDeCredito);
        PuedeComite = sesion.TieneCapacidad(CatalogoPermisos.ResolverSolicitudEnComite);
        PuedeDesembolso = sesion.TieneCapacidad(CatalogoPermisos.DesembolsarCredito);
        PuedeCobrarCuota = sesion.TieneCapacidad(CatalogoPermisos.CobrarCuotaDeCredito);
    }
    public Action<DestinoListadoCredito, string>? SolicitarNavegacion { get; set; }
    public IReadOnlyList<EstadoListadoCredito> Estados => Solicitudes ? EstadoListadoCredito.Solicitudes : EstadoListadoCredito.Creditos;
    [ObservableProperty] public partial int TipoSeleccionado { get; set; }
    [ObservableProperty] public partial EstadoListadoCredito? EstadoSeleccionado { get; set; } = EstadoListadoCredito.Creditos[0];

    [ObservableProperty] public partial string Busqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial bool Cargando { get; private set; }
    [ObservableProperty] public partial string ErrorListado { get; private set; } = string.Empty;
    [ObservableProperty] public partial IReadOnlyList<FilaListadoCredito> Filas { get; private set; } = [];
    [ObservableProperty] public partial long Total { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<ConteoListadoCredito> Conteos { get; private set; } = [];
    [ObservableProperty] public partial int Pagina { get; private set; } = 1;
    public bool Solicitudes => TipoSeleccionado == 1;
    public bool MostrarConteos => Conteos.Count >= 2;
    public bool HayFilas => Filas.Count > 0;
    public bool SinFilas => !Cargando && string.IsNullOrEmpty(ErrorListado) && !HayFilas;
    public bool PuedeAnterior => !Cargando && Pagina > 1;
    public bool PuedeSiguiente => !Cargando && (long)Pagina * TamanoPagina < Total;
    public string TituloReferencia => Solicitudes ? "TRÁMITE" : "OPERACIÓN";
    public int PaginaActual => Pagina;
    public int TotalRegistros => (int)Math.Min(Total, int.MaxValue);
    public int TotalPaginas => Math.Max(1, (int)((TotalRegistros + (long)TamanoPagina - 1) / TamanoPagina));
    public int MostrandoDesde => HayFilas ? (Pagina - 1) * TamanoPagina + 1 : 0;
    public int MostrandoHasta => HayFilas ? MostrandoDesde + Filas.Count - 1 : 0;
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(Pagina + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }
    ICommand IPaginable.PaginaAnteriorCommand => AnteriorCommand;
    ICommand IPaginable.PaginaSiguienteCommand => SiguienteCommand;
    ICommand IPaginable.IrAPaginaCommand => IrAPaginaCommand;

    partial void OnTipoSeleccionadoChanged(int value)
    {
        OnPropertyChanged(nameof(Solicitudes));
        OnPropertyChanged(nameof(TituloReferencia));
        OnPropertyChanged(nameof(Estados));
        EstadoSeleccionado = Estados[0];
        InvalidarResultados();
    }

    partial void OnEstadoSeleccionadoChanged(EstadoListadoCredito? value) => InvalidarResultados();
    partial void OnBusquedaChanged(string oldValue, string newValue)
    {
        if (string.Equals((oldValue ?? string.Empty).Trim(), (newValue ?? string.Empty).Trim(), StringComparison.Ordinal))
        {
            return;
        }

        InvalidarResultados();
        _debounceBusqueda.Programar(BuscarAsync);
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) => ConsultarAsync(1, ct);
    protected override void AlCambiarUsuario()
    {
        _debounceBusqueda.Cancelar();
        InvalidarResultados();
        Busqueda = string.Empty;
        TipoSeleccionado = 0;
        EstadoSeleccionado = EstadoListadoCredito.Creditos[0];
        _debounceBusqueda.Cancelar();
    }

    protected override void AlLiberar()
    {
        _debounceBusqueda.Dispose();
        CancelarConsulta();
    }

    private void CancelarConsulta()
    {
        _consulta++;
        var anterior = _consultaCts;
        _consultaCts = null;
        anterior?.Cancel();
    }

    private void InvalidarResultados()
    {
        _debounceBusqueda.Cancelar();
        CancelarConsulta();
        Filas = [];
        Conteos = [];
        OnPropertyChanged(nameof(MostrarConteos));
        Total = 0;
        ErrorListado = string.Empty;
        Cargando = false;
        Pagina = 1;
        NotificarEstado();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BuscarAsync()
    {
        _debounceBusqueda.Cancelar();
        return ConsultarAsync(1);
    }
    [RelayCommand]
    private Task LimpiarFiltrosAsync()
    {
        Busqueda = string.Empty;
        EstadoSeleccionado = Estados[0];
        return ConsultarAsync(1);
    }
    [RelayCommand] private Task ReintentarAsync() => ConsultarAsync(Pagina);
    [RelayCommand] private Task AnteriorAsync() => PuedeAnterior ? ConsultarAsync(Pagina - 1) : Task.CompletedTask;
    [RelayCommand] private Task SiguienteAsync() => PuedeSiguiente ? ConsultarAsync(Pagina + 1) : Task.CompletedTask;
    [RelayCommand]
    private Task IrAPaginaAsync(int pagina) =>
        !Cargando && pagina > 0 && pagina <= TotalPaginas ? ConsultarAsync(pagina) : Task.CompletedTask;

    internal void AbrirFila(FilaListadoCredito fila)
    {
        // La proyección de créditos conserva el ID de la solicitud de origen.
        // La pestaña, no la presencia de ese ID, decide qué recorrido abrir.
        if (Solicitudes)
        {
            if (fila.TieneSolicitud && PuedeExpediente)
            {
                AbrirExpediente(fila);
            }
            else if (fila.TieneSolicitud && PuedeComite)
            {
                AbrirComite(fila);
            }

            return;
        }

        if (fila.TieneCredito && PuedeDesembolso
            && (string.Equals(fila.Estado, "CONCEDIDO", StringComparison.Ordinal) || !PuedeCobrarCuota))
        {
            AbrirDesembolso(fila);
        }
        else if (fila.TieneCredito && PuedeCobrarCuota)
        {
            AbrirCobrarCuota(fila);
        }
    }

    [RelayCommand]
    private void AbrirExpediente(FilaListadoCredito? fila)
    {
        if (PuedeExpediente && fila?.TieneSolicitud == true)
        {
            SolicitarNavegacion?.Invoke(DestinoListadoCredito.Expediente, fila.SolicitudId);
        }
    }
    [RelayCommand]
    private void AbrirComite(FilaListadoCredito? fila)
    {
        if (PuedeComite && fila?.TieneSolicitud == true)
        {
            SolicitarNavegacion?.Invoke(DestinoListadoCredito.Comite, fila.SolicitudId);
        }
    }
    [RelayCommand]
    private void AbrirDesembolso(FilaListadoCredito? fila)
    {
        if (PuedeDesembolso && fila?.TieneCredito == true)
        {
            SolicitarNavegacion?.Invoke(DestinoListadoCredito.Desembolso, fila.CreditoId);
        }
    }

    [RelayCommand]
    private void AbrirCobrarCuota(FilaListadoCredito? fila)
    {
        if (PuedeCobrarCuota && fila?.TieneCredito == true && !string.IsNullOrWhiteSpace(fila.NumeroOperacion))
        {
            SolicitarNavegacion?.Invoke(DestinoListadoCredito.CobrarCuota, fila.NumeroOperacion);
        }
    }

    private async Task ConsultarAsync(int pagina, CancellationToken ct = default)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        _debounceBusqueda.Cancelar();
        CancelarConsulta();
        using var origen = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _consultaCts = origen;
        ct = origen.Token;
        var consulta = _consulta;
        var version = VersionSesion;
        Cargando = true;
        ErrorListado = string.Empty;
        Filas = [];
        Total = 0;
        Conteos = [];
        OnPropertyChanged(nameof(MostrarConteos));
        NotificarEstado();
        try
        {
            var paginaEfectiva = pagina;
            var respuesta = await SolicitarPaginaAsync(paginaEfectiva);
            if (ct.IsCancellationRequested || consulta != _consulta || !EsSesionVigente(version))
            {
                return;
            }
            if (respuesta.Exito && respuesta.Filas.Count == 0 && respuesta.TotalRegistros > 0 && pagina > 1)
            {
                var totalSeguro = (int)Math.Min(respuesta.TotalRegistros, int.MaxValue);
                paginaEfectiva = Math.Max(1, (int)((totalSeguro + (long)TamanoPagina - 1) / TamanoPagina));
                respuesta = await SolicitarPaginaAsync(paginaEfectiva);
                if (ct.IsCancellationRequested || consulta != _consulta || !EsSesionVigente(version))
                {
                    return;
                }
            }
            if (!respuesta.Exito)
            {
                ErrorListado = respuesta.Error?.Mensaje ?? "No se pudo consultar el listado.";
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }
            Filas = respuesta.Filas.Select(f => new FilaListadoCredito(f.CreditoId, f.SolicitudId,
                f.NumeroOperacion, f.NombreSocio, f.IdentificacionEnmascarada, f.Estado, f.MontoCentavos)).ToArray();
            Total = respuesta.TotalRegistros;
            Pagina = Total == 0 ? 1 : Math.Clamp(paginaEfectiva, 1, TotalPaginas);
            Conteos = respuesta.ConteosPorEstado.OrderBy(x => x.Key).Select(x => new ConteoListadoCredito(EstadoListadoCredito.DesdeCodigo(x.Key).Etiqueta, x.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray();
            OnPropertyChanged(nameof(MostrarConteos));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (InvalidOperationException) when (Canal.SesionBloqueada)
        {
        }
        catch (ObjectDisposedException)
        {
            if (consulta == _consulta && EsSesionVigente(version))
            {
                ErrorListado = "La conexión ya no está disponible.";
            }
        }
        catch (RpcException ex)
        {
            if (ct.IsCancellationRequested || consulta != _consulta || !EsSesionVigente(version))
            {
                return;
            }
            ErrorListado = "No se pudo consultar el listado. Compruebe la conexión e intente nuevamente.";
            NotificarErrorSesion(ex.Trailers.GetValue("codigo-error"));
        }
        finally
        {
            if (ReferenceEquals(_consultaCts, origen))
            {
                _consultaCts = null;
            }
            if (consulta == _consulta && EsSesionVigente(version))
            {
                Cargando = false;
                NotificarEstado();
            }
        }

        async Task<ListarCreditoYSolicitudesRespuesta> SolicitarPaginaAsync(int paginaSolicitada)
        {
            using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>().ListarCreditoYSolicitudesAsync(
                new ListarCreditoYSolicitudesSolicitud
                {
                    Busqueda = Busqueda.Trim(),
                    Estado = EstadoSeleccionado?.Codigo ?? string.Empty,
                    Pagina = paginaSolicitada,
                    TamanoPagina = TamanoPagina,
                    Solicitudes = Solicitudes
                }, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
            return await llamada.ResponseAsync;
        }
    }

    private void NotificarEstado()
    {
        OnPropertyChanged(nameof(HayFilas));
        OnPropertyChanged(nameof(SinFilas));
        OnPropertyChanged(nameof(PuedeAnterior));
        OnPropertyChanged(nameof(PuedeSiguiente));
        OnPropertyChanged(nameof(PaginaActual));
        OnPropertyChanged(nameof(TotalPaginas));
        OnPropertyChanged(nameof(TotalRegistros));
        OnPropertyChanged(nameof(MostrandoDesde));
        OnPropertyChanged(nameof(MostrandoHasta));
        OnPropertyChanged(nameof(NumerosPagina));
    }
}
