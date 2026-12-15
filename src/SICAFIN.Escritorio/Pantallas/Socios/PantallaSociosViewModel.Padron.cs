using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record FilaPadronSocio(PadronSocioResumen Socio)
{
    public string Iniciales => PantallaSociosViewModel.ObtenerIniciales(Socio.NombreCompleto);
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
    private const int TamanoPaginaPadron = 20;
    private string _busquedaAplicada = string.Empty;
    private string _estadoAplicado = string.Empty;

    public IReadOnlyList<Opcion> EstadosPadron { get; } =
        [new("", "Todos los estados"), new("ACTIVO", "Activo"), new("RETIRADO", "Retirado"),
         new("EXCLUIDO", "Excluido"), new("FALLECIDO", "Fallecido")];

    [ObservableProperty] public partial string BusquedaPadron { get; set; } = string.Empty;
    [ObservableProperty] public partial Opcion? EstadoPadron { get; set; }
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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FechaIngresoFicha))]
    public partial FilaPadronSocio? FilaFicha { get; private set; }

    public bool MostrarPadron => !MostrarAltaPersona && !HayPersona;
    public bool MostrarFichaSocio => HayPersona && !MostrarAltaPersona;
    public bool PadronTieneResultados => FilasPadron.Count > 0;
    public bool MostrarPadronVacio => PadronConsultado && !PadronTieneResultados && !CargandoPadron;
    public string InicialesFicha => ObtenerIniciales(NombrePersona);
    public string EstadoFicha => EtiquetaEstado(Persona?.EstadoSocio);
    public string TipoInsigniaFicha => TipoInsigniaEstado(Persona?.EstadoSocio);
    public string NumeroFicha => ValorVisible(Persona?.NumeroSocio);
    public string DocumentoFicha => Persona is { } p ? $"{EtiquetaDocumento(p.TipoIdentificacion)} · {p.Identificacion}" : "—";
    public string CorreoFicha => ContactoPrincipalFicha("EMAIL");
    public string CelularFicha => ContactoPrincipalFicha("CELULAR");
    public string FechaIngresoFicha => FilaFicha?.FechaIngreso ?? "—";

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

    [RelayCommand]
    private Task ConsultarPadronAsync(CancellationToken ct) =>
        CargarPadronAsync(1, BusquedaPadron.Trim(), EstadoPadron?.Codigo ?? string.Empty, ct);

    [RelayCommand]
    private Task LimpiarFiltrosPadronAsync(CancellationToken ct)
    {
        if (CargandoPadron)
        {
            return Task.CompletedTask;
        }

        BusquedaPadron = string.Empty;
        EstadoPadron = EstadosPadron[0];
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
    private Task VolverAlPadronAsync(CancellationToken ct)
    {
        if (Ocupado || MostrarEditorContacto || Canal.ComandoPendienteId is not null)
        {
            return Task.CompletedTask;
        }

        LimpiarResultado();
        LimpiarCicloSocio();
        Mensaje = null;
        return CargarPadronAsync(1, _busquedaAplicada, _estadoAplicado, ct);
    }

    [RelayCommand]
    private async Task AbrirFichaPadronAsync(FilaPadronSocio? fila, CancellationToken ct)
    {
        if (fila is null || Ocupado || !MostrarPadron || !FilasPadron.Contains(fila))
        {
            return;
        }

        TipoIdentificacion = TiposIdentificacion.FirstOrDefault(t => t.Codigo == fila.Socio.TipoIdentificacion);
        Identificacion = fila.Socio.Identificacion;
        await AbrirFichaPorDocumentoAsync(ct);
        if (Persona?.PersonaId == fila.Socio.PersonaId)
        {
            FilaFicha = fila;
        }
    }

    [RelayCommand]
    private async Task AbrirFichaPorDocumentoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !MostrarPadron)
        {
            return;
        }

        LimpiarCicloSocio();
        await BuscarAsync(ct);
        if (Persona is not { } persona)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(persona.SocioId))
        {
            BajaSocioId = LiquidacionSocioId = persona.SocioId;
            var fila = FilasPadron.FirstOrDefault(fila => fila.Socio.SocioId == persona.SocioId)
                ?? await ObtenerFilaFichaAsync(persona, ct);
            if (!ct.IsCancellationRequested && ReferenceEquals(Persona, persona))
            {
                FilaFicha = fila;
            }
        }
    }

    private async Task<FilaPadronSocio?> ObtenerFilaFichaAsync(PersonaResumen persona, CancellationToken ct)
    {
        var version = VersionSesion;
        try
        {
            using var llamada = SolicitarPadron(1, persona.Identificacion, string.Empty, ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || !EsSesionVigente(version) || !ReferenceEquals(Persona, persona))
            {
                return null;
            }

            if (!respuesta.Exito)
            {
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return null;
            }

            return respuesta.Socios.FirstOrDefault(socio => socio.SocioId == persona.SocioId) is { } fila
                ? new FilaPadronSocio(fila)
                : null;
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && EsSesionVigente(version) && ReferenceEquals(Persona, persona))
            {
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }

            return null;
        }
    }

    private async Task CargarPadronAsync(int pagina, string busqueda, string estado, CancellationToken ct)
    {
        if (CargandoPadron || UsuarioActualId is null)
        {
            return;
        }

        var version = VersionSesion;
        CargandoPadron = true;
        ErrorPadron = null;
        try
        {
            using var llamada = SolicitarPadron(pagina, busqueda, estado, ct);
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

            _busquedaAplicada = busqueda;
            _estadoAplicado = estado;
            TotalRegistros = respuesta.TotalRegistros;
            PaginaActual = respuesta.TotalRegistros == 0 ? 1 : pagina;
            TotalPadron = respuesta.TotalPadron;
            TotalPadronActivos = respuesta.TotalActivos;
            TotalPadronFallecidos = respuesta.TotalFallecidos;
            TotalPadronRetirosYExclusiones = respuesta.TotalInactivosOBaja - respuesta.TotalFallecidos;
            FilasPadron = [.. respuesta.Socios.Select(static socio => new FilaPadronSocio(socio))];
            PadronConsultado = true;
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && EsSesionVigente(version))
            {
                RechazarPadron(null, error.Trailers.GetValue("codigo-error"));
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
        BusquedaPadron = _busquedaAplicada = _estadoAplicado = string.Empty;
        EstadoPadron = EstadosPadron[0];
        ErrorPadron = null;
        CargandoPadron = false;
        LimpiarDatosPadron();
    }

    private string ContactoPrincipalFicha(string tipo) => ValorVisible(Persona?.Contactos
        .FirstOrDefault(c => c.Principal && c.Tipo == tipo)?.Valor);

    private static string ValorVisible(string? valor) => string.IsNullOrWhiteSpace(valor) ? "—" : valor;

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
