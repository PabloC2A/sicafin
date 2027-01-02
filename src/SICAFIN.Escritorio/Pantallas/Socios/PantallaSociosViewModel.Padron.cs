using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record FilaPadronSocio(PadronSocioResumen Socio)
{
    public string Iniciales => PantallaSociosViewModel.ObtenerIniciales(Socio.NombreCompleto);
    public bool PermiteBaja => Socio.Estado == "ACTIVO";
    public string Nombre => Socio.NombreCompleto;
    public string Numero => Socio.NumeroSocio;
    public string Documento => $"{PantallaSociosViewModel.EtiquetaDocumento(Socio.TipoIdentificacion)} · {Socio.Identificacion}";
    public string Contacto => string.Join(" · ", new[] { Socio.TelefonoPrincipal, Socio.CorreoPrincipal }.Where(static texto => texto.Length > 0));
    public string FechaIngreso => FechaVisible.Formatear(Socio.FechaIngreso);
    public string Estado => PantallaSociosViewModel.EtiquetaEstado(Socio.Estado);
    public string TipoInsignia => PantallaSociosViewModel.TipoInsigniaEstado(Socio.Estado);
}
public sealed partial class PantallaSociosViewModel : IPaginable
{
    private const int TamanoPaginaPadron = PaginadorLista<FilaPadronSocio>.TamanoPaginaPredeterminado;
    private string _busquedaAplicada = string.Empty;
    private string _estadoAplicado = string.Empty;
    private bool _suprimirConsultaEstado;
    private string? _textoPadronPendiente;

    public IReadOnlyList<Opcion> EstadosPadron { get; } =
        [new("", "Todos los estados"), new("ACTIVO", "Activo"), new("RETIRADO", "Retirado"),
         new("EXCLUIDO", "Excluido"), new("FALLECIDO", "Fallecido")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayFiltrosPadron), nameof(TituloPadronVacio), nameof(MensajePadronVacio), nameof(TextoAccionPadronVacio), nameof(MostrarAccionPadronVacio))]
    public partial string BusquedaPadron { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayFiltrosPadron), nameof(TituloPadronVacio), nameof(MensajePadronVacio), nameof(TextoAccionPadronVacio), nameof(MostrarAccionPadronVacio))]
    public partial Opcion? EstadoPadron { get; set; }

    [ObservableProperty]
    public partial FilaPadronSocio? FilaPadronSeleccionada { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarPadronVacio))]
    public partial bool CargandoPadron { get; private set; }
    [ObservableProperty] public partial string? ErrorPadron { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PadronTieneResultados), nameof(MostrarPadronVacio))]
    public partial IReadOnlyList<FilaPadronSocio> FilasPadron { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrandoDesde), nameof(MostrandoHasta), nameof(NumerosPagina))]
    [NotifyCanExecuteChangedFor(nameof(PaginaAnteriorPadronCommand), nameof(PaginaSiguientePadronCommand))]
    public partial int PaginaActual { get; private set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalPaginas), nameof(MostrandoDesde), nameof(MostrandoHasta), nameof(NumerosPagina))]
    [NotifyCanExecuteChangedFor(nameof(PaginaSiguientePadronCommand))]
    public partial int TotalRegistros { get; private set; }

    [ObservableProperty] public partial int TotalPadron { get; private set; }
    [ObservableProperty] public partial int TotalPadronActivos { get; private set; }
    [ObservableProperty] public partial int TotalPadronRetirosYExclusiones { get; private set; }
    [ObservableProperty] public partial int TotalPadronFallecidos { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarPadronVacio))]
    public partial bool PadronConsultado { get; private set; }

    public bool MostrarPadron => !MostrarAltaPersona;
    public bool MostrarBotonNuevaPersona => PuedeGestionarPersona && MostrarPadron;
    public bool HayFiltrosPadron => !string.IsNullOrWhiteSpace(BusquedaPadron) || !string.IsNullOrEmpty(EstadoPadron?.Codigo);
    public bool PadronTieneResultados => FilasPadron.Count > 0;
    public bool MostrarPadronVacio => PadronConsultado && !PadronTieneResultados && !CargandoPadron && string.IsNullOrWhiteSpace(ErrorPadron);
    public string TituloPadronVacio => HayFiltrosPadron ? "No se encontraron socios" : "Aún no hay socios registrados";
    public string MensajePadronVacio => HayFiltrosPadron
        ? "Pruebe otro nombre, documento, número de socio o estado."
        : "Registre una persona o admita su primer socio desde Operaciones para construir el padrón.";
    public string TextoAccionPadronVacio => HayFiltrosPadron ? "Restablecer filtros" : "Registrar persona";
    public bool MostrarAccionPadronVacio => HayFiltrosPadron || MostrarBotonNuevaPersona;

    private bool PuedeRetrocederPadron => PaginaActual > 1;
    private bool PuedeAvanzarPadron => PaginaActual < TotalPaginas;

    public int TotalPaginas => Math.Max(1, (int)Math.Ceiling(TotalRegistros / (double)TamanoPaginaPadron));
    public int MostrandoDesde => TotalRegistros == 0 ? 0 : ((PaginaActual - 1) * TamanoPaginaPadron) + 1;
    public int MostrandoHasta => (int)Math.Min((long)PaginaActual * TamanoPaginaPadron, TotalRegistros);
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    ICommand IPaginable.PaginaAnteriorCommand => PaginaAnteriorPadronCommand;
    ICommand IPaginable.PaginaSiguienteCommand => PaginaSiguientePadronCommand;
    ICommand IPaginable.IrAPaginaCommand => IrAPaginaPadronCommand;

    partial void OnEstadoPadronChanged(Opcion? value)
    {
        if (!_suprimirConsultaEstado && PadronConsultado && !CargandoPadron)
        {
            _ = ConsultarPadronCommand.ExecuteAsync(null);
        }
    }

    [RelayCommand]
    private Task AccionPadronVacioAsync(CancellationToken ct)
    {
        if (HayFiltrosPadron)
        {
            return LimpiarFiltrosPadronAsync(ct);
        }

        NuevaPersona();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task AbrirFichaSeleccionadaAsync(CancellationToken ct) => AbrirFichaPadronAsync(FilaPadronSeleccionada, ct);

    [RelayCommand]
    private Task ConsultarPadronAsync(CancellationToken ct) =>
        CargarPadronAsync(1, BusquedaPadron.Trim(), EstadoPadron?.Codigo ?? string.Empty, ct);

    [RelayCommand]
    private Task ActualizarPadronAsync() => BuscarPadronTextoAsync(Buscador.Texto);

    private Task BuscarPadronTextoAsync(string texto)
    {
        CancelarDebouncePadron();
        BusquedaPadron = texto;
        return ConsultarPadronCommand.ExecuteAsync(null);
    }

    private Task BuscarPadronPorDebounceAsync(string texto)
    {
        if (!string.Equals(texto, BusquedaPadron, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        if (CargandoPadron)
        {
            _textoPadronPendiente = texto;
            return Task.CompletedTask;
        }

        var estado = EstadoPadron?.Codigo ?? string.Empty;
        return string.Equals(texto.Trim(), _busquedaAplicada, StringComparison.Ordinal)
            && string.Equals(estado, _estadoAplicado, StringComparison.Ordinal)
            ? Task.CompletedTask
            : BuscarPadronTextoAsync(texto);
    }

    private void CancelarDebouncePadron()
    {
        _textoPadronPendiente = null;
        _debouncePadron.Cancelar();
    }

    partial void OnBusquedaPadronChanged(string value)
    {
        if (Buscador.Texto != value)
        {
            Buscador.Texto = value;
        }
    }

    [RelayCommand]
    private Task LimpiarFiltrosPadronAsync(CancellationToken ct)
    {
        if (CargandoPadron)
        {
            return Task.CompletedTask;
        }

        _suprimirConsultaEstado = true;
        try
        {
            Buscador.Texto = BusquedaPadron = string.Empty;
            EstadoPadron = EstadosPadron[0];
        }
        finally
        {
            _suprimirConsultaEstado = false;
        }

        return ConsultarPadronAsync(ct);
    }

    [RelayCommand(CanExecute = nameof(PuedeRetrocederPadron))]
    private Task PaginaAnteriorPadronAsync(CancellationToken ct) => IrAPaginaPadronAsync(PaginaActual - 1, ct);

    [RelayCommand(CanExecute = nameof(PuedeAvanzarPadron))]
    private Task PaginaSiguientePadronAsync(CancellationToken ct) => IrAPaginaPadronAsync(PaginaActual + 1, ct);

    [RelayCommand]
    private Task IrAPaginaPadronAsync(int pagina, CancellationToken ct) =>
        pagina < 1 || pagina > TotalPaginas || pagina == PaginaActual
            ? Task.CompletedTask : CargarPadronAsync(pagina, _busquedaAplicada, _estadoAplicado, ct);


    [RelayCommand]
    private Task AbrirFichaPadronAsync(FilaPadronSocio? fila, CancellationToken ct) =>
        fila is not null && FilasPadron.Contains(fila) && !ct.IsCancellationRequested
            ? AbrirFichaSugeridaAsync(OpcionBusquedaSocio.DesdePadron(fila.Socio)) : Task.CompletedTask;

    private Task AbrirFichaSugeridaAsync(OpcionBusquedaSocio opcion)
    {
        CancelarDebouncePadron();
        return PuedeGestionarPersona && !MostrarAltaPersona && PuedeEditar
            ? NavegarAsync(DestinoSocios.Ficha, opcion) : Task.CompletedTask;
    }

    [RelayCommand]
    private Task AbrirBajaPadronAsync(FilaPadronSocio? fila) =>
        fila is { PermiteBaja: true } && PuedeDarDeBajaSocio && PuedeEditar && FilasPadron.Contains(fila)
            ? NavegarAsync(DestinoSocios.Baja, OpcionBusquedaSocio.DesdePadron(fila.Socio)) : Task.CompletedTask;

    private async Task CargarPadronAsync(int pagina, string busqueda, string estado, CancellationToken ct)
    {
        if (CargandoPadron || UsuarioActualId is null)
        {
            return;
        }

        CancelarDebouncePadron();
        var version = VersionSesion;
        var paginaActual = pagina;
        var busquedaActual = busqueda;
        var estadoActual = estado;
        CargandoPadron = true;
        try
        {
            while (true)
            {
                ErrorPadron = null;
                try
                {
                    using var llamada = SolicitarPadron(paginaActual, busquedaActual, estadoActual, ct);
                    var respuesta = await llamada.ResponseAsync;
                    if (ct.IsCancellationRequested || !EsSesionVigente(version))
                    {
                        return;
                    }

                    if (!respuesta.Exito)
                    {
                        RechazarPadron(respuesta.Error?.Mensaje, respuesta.Error?.Codigo);
                        return;
                    }

                    _busquedaAplicada = busquedaActual;
                    _estadoAplicado = estadoActual;
                    TotalRegistros = respuesta.TotalRegistros;
                    PaginaActual = respuesta.TotalRegistros == 0 ? 1 : paginaActual;
                    TotalPadron = respuesta.TotalPadron;
                    TotalPadronActivos = respuesta.TotalActivos;
                    TotalPadronFallecidos = respuesta.TotalFallecidos;
                    TotalPadronRetirosYExclusiones = respuesta.TotalInactivosOBaja - respuesta.TotalFallecidos;
                    FilasPadron = [.. respuesta.Socios.Select(static socio => new FilaPadronSocio(socio))];
                    PadronConsultado = true;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    return;
                }
                catch (InvalidOperationException) when (Canal.SesionBloqueada)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    if (!ct.IsCancellationRequested && EsSesionVigente(version))
                    {
                        RechazarPadron("La conexión ya no está disponible.", null);
                    }
                    return;
                }
                catch (RpcException error)
                {
                    if (!ct.IsCancellationRequested && EsSesionVigente(version))
                    {
                        if (CanalServicio.EsFalloDeConexion(error))
                        {
                            LimpiarDatosPadron();
                            ErrorPadron = null;
                        }
                        else
                        {
                            RechazarPadron(MensajeErrorRpcPadron(error), error.Trailers.GetValue("codigo-error"));
                        }
                    }
                }

                if (ct.IsCancellationRequested || !EsSesionVigente(version) || _textoPadronPendiente is not { } pendiente)
                {
                    break;
                }

                _textoPadronPendiente = null;
                if (!string.Equals(pendiente, BusquedaPadron, StringComparison.Ordinal))
                {
                    break;
                }

                var estadoSiguiente = EstadoPadron?.Codigo ?? string.Empty;
                if (string.Equals(pendiente.Trim(), _busquedaAplicada, StringComparison.Ordinal)
                    && string.Equals(estadoSiguiente, _estadoAplicado, StringComparison.Ordinal))
                {
                    break;
                }

                paginaActual = 1;
                busquedaActual = pendiente.Trim();
                estadoActual = estadoSiguiente;
            }
        }
        finally
        {
            if (EsSesionVigente(version))
            {
                CargandoPadron = false;
            }
        }
    }

    private AsyncUnaryCall<ListarPadronSociosRespuesta> SolicitarPadron(int pagina, string busqueda, string estado, CancellationToken ct) =>
        Canal.Cliente<ServicioSocios.ServicioSociosClient>().ListarPadronSociosAsync(
            new ListarPadronSociosSolicitud { Busqueda = busqueda, Estado = estado, Pagina = pagina, TamanoPagina = TamanoPaginaPadron },
            deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);

    private void RechazarPadron(string? mensaje, string? codigo)
    {
        LimpiarDatosPadron();
        ErrorPadron = mensaje ?? "No se pudo consultar el padrón. Compruebe la conexión e intente nuevamente.";
        NotificarErrorSesion(codigo);
    }

    private void LimpiarDatosPadron()
    {
        FilasPadron = [];
        PaginaActual = 1;
        TotalRegistros = TotalPadron = TotalPadronActivos = TotalPadronRetirosYExclusiones = TotalPadronFallecidos = 0;
        PadronConsultado = false;
    }

    private void ReiniciarPadron()
    {
        _suprimirConsultaEstado = true;
        try
        {
            Buscador.Texto = BusquedaPadron = _busquedaAplicada = _estadoAplicado = string.Empty;
            EstadoPadron = EstadosPadron[0];
            FilaPadronSeleccionada = null;
            ErrorPadron = null;
            CargandoPadron = false;
            LimpiarDatosPadron();
        }
        finally
        {
            _suprimirConsultaEstado = false;
            CancelarDebouncePadron();
        }
    }

    private static string MensajeErrorRpcPadron(RpcException error) => error.StatusCode switch
    {
        StatusCode.Unimplemented => "El servidor activo aún no expone el servicio de padrón; reinicie SICAFIN.Servicio.",
        StatusCode.Unauthenticated => "La sesión ya no es válida; vuelva a iniciar sesión para consultar el padrón.",
        StatusCode.DeadlineExceeded => "La consulta del padrón tardó más de lo esperado. Intente nuevamente.",
        _ => $"No se pudo consultar el padrón ({error.StatusCode}). Intente actualizar nuevamente.",
    };


    private static bool EsDocumentoExacto(string texto, out string tipo)
    {
        if (texto.Length == 10 && texto.All(char.IsAsciiDigit))
        {
            tipo = "C";
            return true;
        }

        if (texto.Length == 13 && texto.All(char.IsAsciiDigit))
        {
            tipo = "R";
            return true;
        }

        tipo = string.Empty;
        return false;
    }

    internal static string ObtenerIniciales(string nombre) => string.Concat(nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Take(2).Select(static palabra => char.ToUpperInvariant(palabra[0])));

    internal static string EtiquetaDocumento(string tipo) => tipo switch
    {
        "C" => "Cédula",
        "R" => "RUC",
        "P" => "Pasaporte",
        "F" => "Refugiado",
        _ => "Documento",
    };

    internal static string EtiquetaEstado(string? estado) => estado switch
    {
        "ACTIVO" => "Activo",
        "RETIRADO" => "Retirado",
        "EXCLUIDO" => "Excluido",
        "FALLECIDO" => "Fallecido",
        _ => "Persona registrada",
    };

    internal static string TipoInsigniaEstado(string? estado) => estado switch
    {
        "ACTIVO" => "activa",
        "EXCLUIDO" => "rechazada",
        "RETIRADO" or "FALLECIDO" => "inactiva",
        _ => "info",
    };
}
