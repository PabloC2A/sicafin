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
    private bool _suprimirConsultaEstado;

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
    [NotifyPropertyChangedFor(nameof(MostrarPadron), nameof(MostrarPanelTabs), nameof(MostrarVolverALista),
        nameof(MostrarBotonNuevaPersona), nameof(MostrarMenuOperacionesPadron),
        nameof(TituloVistaSocios), nameof(RutaVistaSocios), nameof(SubtituloVistaSocios))]
    public partial bool MostrarOperacionesCiclo { get; private set; }

    [ObservableProperty]
    public partial FilaPadronSocio? FilaPadronSeleccionada { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DocumentoFichaVisible), nameof(CorreoFichaVisible), nameof(CelularFichaVisible))]
    public partial bool MostrarDatosSensibles { get; private set; }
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

    public bool MostrarPadron => !MostrarAltaPersona && !HayPersona && !MostrarOperacionesCiclo;
    public bool MostrarFichaSocio => HayPersona && !MostrarAltaPersona;
    public bool MostrarPanelTabs => (HayPersona || MostrarOperacionesCiclo) && !MostrarAltaPersona;
    public bool MostrarVolverALista => MostrarPanelTabs;
    public bool MostrarMenuOperacionesPadron => MostrarPadron && (PuedeAdmitirSocio || PuedeDarDeBajaSocio || PuedeVerLiquidacion);
    public bool EsSocioActual => !string.IsNullOrWhiteSpace(Persona?.SocioId);
    public bool NoEsSocioActual => Persona is not null && !EsSocioActual;
    public bool MostrarAccionAdmitir => PuedeAdmitirSocio && NoEsSocioActual;
    public bool MostrarAccionBaja => PuedeDarDeBajaSocio && EsSocioActual;
    public bool MostrarAccionLiquidacion => PuedeVerLiquidacion && EsSocioActual;
    public bool HayFiltrosPadron => !string.IsNullOrWhiteSpace(BusquedaPadron) || !string.IsNullOrEmpty(EstadoPadron?.Codigo);
    public bool PadronTieneResultados => FilasPadron.Count > 0;
    public bool MostrarPadronVacio => PadronConsultado && !PadronTieneResultados && !CargandoPadron && string.IsNullOrWhiteSpace(ErrorPadron);
    public string TituloPadronVacio => HayFiltrosPadron ? "No se encontraron socios" : "Aún no hay socios registrados";
    public string MensajePadronVacio => HayFiltrosPadron
        ? "Pruebe otro nombre, documento, número de socio o estado."
        : "Registre una persona o admita su primer socio desde Operaciones para construir el padrón.";
    public string TextoAccionPadronVacio => HayFiltrosPadron ? "Restablecer filtros" : "Registrar persona";
    public bool MostrarAccionPadronVacio => HayFiltrosPadron || MostrarBotonNuevaPersona;
    public string TipoPersonaFicha => Persona?.TipoPersona switch { "J" => "Persona jurídica", "N" => "Persona natural", _ => "—" };
    public string FechaNacimientoFicha => ValorVisible(Persona is { FechaNacimiento.Length: > 0 } p ? FechaVisible.Formatear(p.FechaNacimiento) : null);
    public string GeneroFicha => FormatearCatalogoTexto(Persona?.Genero);
    public string EstadoCivilFicha => FormatearCatalogoTexto(Persona?.EstadoCivil);
    public string NacionalidadFicha => ValorVisible(Persona?.Nacionalidad);
    public string NivelInstruccionFicha => FormatearCatalogoTexto(Persona?.NivelInstruccion);
    public string ActividadEconomicaFicha => FormatearCatalogoTexto(Persona?.ActividadEconomica);
    public string IngresoMensualFicha => Persona is { } p ? $"$ {p.IngresoMensualCentavos / 100m:N2}" : "—";
    public string CondicionPepFicha => Persona?.EsPep == true ? "Sí (PEP)" : Persona?.EsPep == false ? "No" : "No declarado";
    public string EmprendimientoFicha => Persona?.EnRegistroEmprendimiento == true ? "Sí" : Persona is not null ? "No" : "—";
    public bool TieneDireccionesFicha => Persona?.Direcciones.Count > 0;
    public bool SinDireccionesFicha => Persona is not null && Persona.Direcciones.Count == 0;
    public bool TieneContactosFicha => Persona?.Contactos.Count > 0;
    public bool SinContactosFicha => Persona is not null && Persona.Contactos.Count == 0;
    public string InicialesFicha => ObtenerIniciales(NombrePersona);
    public string InicialAvatarFicha => string.IsNullOrWhiteSpace(NombrePersona)
        ? "S"
        : char.ToUpperInvariant(NombrePersona.Trim()[0]).ToString();
    public string EstadoFicha => EtiquetaEstado(Persona?.EstadoSocio);
    public string TipoInsigniaFicha => TipoInsigniaEstado(Persona?.EstadoSocio);
    public string NumeroFicha => ValorVisible(Persona?.NumeroSocio);
    public string DocumentoFicha => Persona is { } p ? $"{EtiquetaDocumento(p.TipoIdentificacion)} · {p.Identificacion}" : "—";
    public string DocumentoFichaVisible => MostrarDatosSensibles ? DocumentoFicha : EnmascararDocumento(Persona?.TipoIdentificacion, Persona?.Identificacion);
    public string CorreoFicha => ContactoPrincipalFicha("EMAIL");
    public string CorreoFichaVisible => MostrarDatosSensibles ? CorreoFicha : EnmascararCorreo(CorreoFicha);
    public string CelularFicha => ContactoPrincipalFicha("CELULAR");
    public string CelularFichaVisible => MostrarDatosSensibles ? CelularFicha : EnmascararTelefono(CelularFicha);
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

    partial void OnEstadoPadronChanged(Opcion? value)
    {
        if (!_suprimirConsultaEstado && PadronConsultado && !CargandoPadron)
        {
            _ = ConsultarPadronCommand.ExecuteAsync(null);
        }
    }

    [RelayCommand]
    private void AlternarDatosSensibles() => MostrarDatosSensibles = !MostrarDatosSensibles;

    [RelayCommand]
    private void IrAPestanaFicha(string? indiceTexto)
    {
        if (!int.TryParse(indiceTexto, out var indice) || indice < 0 || indice > 3)
        {
            return;
        }

        IndicePestana = indice;
        if (indice == 1 && Persona is { } persona)
        {
            AdmisionPersonaId = persona.PersonaId;
            TipoIdentificacionAdmisionBusqueda = EtiquetaDocumento(persona.TipoIdentificacion);
            IdentificacionAdmisionBusqueda = persona.Identificacion;
        }
        else if (indice == 2 && Persona is { SocioId.Length: > 0 } socio)
        {
            BajaSocioId = socio.SocioId;
            TipoIdentificacionBajaBusqueda = EtiquetaDocumento(socio.TipoIdentificacion);
            IdentificacionBajaBusqueda = socio.Identificacion;
        }
        else if (indice == 3 && Persona is { SocioId.Length: > 0 } socioLiq)
        {
            LiquidacionSocioId = socioLiq.SocioId;
        }
    }

    internal void NavegarVistaDirecta(int? indicePestana)
    {
        AltaPersona = null;
        Mensaje = null;
        if (indicePestana is null)
        {
            MostrarOperacionesCiclo = false;
            Persona = null;
            FilaFicha = null;
            return;
        }

        if (indicePestana.Value is >= 0 and <= 3)
        {
            IndicePestana = indicePestana.Value;
            MostrarOperacionesCiclo = true;
        }
    }

    [RelayCommand]
    private void AbrirOperacionCiclo(string? indiceTexto)
    {
        if (!int.TryParse(indiceTexto, out var indice) || indice < 1 || indice > 3)
        {
            return;
        }

        Mensaje = null;
        IndicePestana = indice;
        MostrarOperacionesCiclo = true;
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
    private async Task ConsultarPadronAsync(CancellationToken ct)
    {
        var busqueda = BusquedaPadron.Trim();
        var estado = EstadoPadron?.Codigo ?? string.Empty;
        await CargarPadronAsync(1, busqueda, estado, ct);

        if (PadronConsultado
            && TotalRegistros == 0
            && string.IsNullOrEmpty(estado)
            && PuedeEditar
            && EsDocumentoExacto(busqueda, out var tipo))
        {
            TipoIdentificacion = TiposIdentificacion.FirstOrDefault(t => t.Codigo == tipo);
            Identificacion = busqueda;
            LimpiarCicloSocio();
            await BuscarAsync(ct);
            if (Persona is { } persona)
            {
                if (!string.IsNullOrWhiteSpace(persona.SocioId))
                {
                    BajaSocioId = LiquidacionSocioId = persona.SocioId;
                }
            }
            else if (string.IsNullOrEmpty(ErrorPadron))
            {
                Mensaje = null;
            }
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
            BusquedaPadron = string.Empty;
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
    private Task VolverAlPadronAsync(CancellationToken ct)
    {
        if (Ocupado || MostrarEditorContacto || Canal.ComandoPendienteId is not null)
        {
            return Task.CompletedTask;
        }

        MostrarOperacionesCiclo = false;
        MostrarDatosSensibles = false;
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
        if (!PuedeEditar || MostrarAltaPersona)
        {
            return;
        }

        MostrarDatosSensibles = false;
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
                RechazarPadron(MensajeErrorRpcPadron(error), error.Trailers.GetValue("codigo-error"));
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
            BusquedaPadron = _busquedaAplicada = _estadoAplicado = string.Empty;
            EstadoPadron = EstadosPadron[0];
            FilaPadronSeleccionada = null;
            MostrarOperacionesCiclo = false;
            MostrarDatosSensibles = false;
            ErrorPadron = null;
            CargandoPadron = false;
            LimpiarDatosPadron();
        }
        finally
        {
            _suprimirConsultaEstado = false;
        }
    }

    private string ContactoPrincipalFicha(string tipo) => ValorVisible(Persona?.Contactos
        .FirstOrDefault(c => c.Principal && c.Tipo == tipo)?.Valor);

    private static string ValorVisible(string? valor) => string.IsNullOrWhiteSpace(valor) ? "—" : valor;

    private static string MensajeErrorRpcPadron(RpcException error) => error.StatusCode switch
    {
        StatusCode.Unavailable => "No se pudo conectar con el servidor para consultar el padrón.",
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

    private static string FormatearCatalogoTexto(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return "—";
        }

        var texto = valor.Trim().Replace('_', ' ').ToLowerInvariant();
        return $"{char.ToUpperInvariant(texto[0])}{texto[1..]}";
    }

    private static string EnmascararDocumento(string? tipo, string? numero)
    {
        if (string.IsNullOrWhiteSpace(numero))
        {
            return "—";
        }

        var limpio = numero.Trim();
        var visible = limpio.Length <= 4 ? limpio : string.Concat(new string('•', Math.Min(6, limpio.Length - 4)), limpio[^4..]);
        return $"{EtiquetaDocumento(tipo ?? string.Empty)}: {visible}";
    }

    private static string EnmascararCorreo(string correo)
    {
        if (string.IsNullOrWhiteSpace(correo) || correo == "—")
        {
            return "—";
        }

        var indiceArroba = correo.IndexOf('@');
        if (indiceArroba <= 1)
        {
            return correo;
        }

        return $"{correo[0]}••••{correo[indiceArroba..]}";
    }

    private static string EnmascararTelefono(string telefono)
    {
        if (string.IsNullOrWhiteSpace(telefono) || telefono == "—")
        {
            return "—";
        }

        var limpio = telefono.Trim();
        return limpio.Length <= 4 ? limpio : string.Concat(new string('•', Math.Min(6, limpio.Length - 4)), limpio[^4..]);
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
