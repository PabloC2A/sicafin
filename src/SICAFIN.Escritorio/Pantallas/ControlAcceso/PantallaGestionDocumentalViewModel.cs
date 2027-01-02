using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción legible para listas desplegables en Gestión Documental.</summary>
public sealed record OpcionDocumentalCatalogo(string Id, string Etiqueta)
{
    public override string ToString() => Etiqueta;
}

/// <summary>
/// Pantalla dedicada de Gestión Documental Financiera y Políticas Institucionales versionadas,
/// conectada a <see cref="ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient"/>.
/// </summary>
public sealed partial class PantallaGestionDocumentalViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaGestionDocumentalViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorSocio = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioAsync, BuscarTextoSocioAsync);
        BuscadorSocio.PropertyChanged += AlCambiarTextoSocio;
        BuscadorSocioRegistro = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioRegistroAsync, BuscarTextoSocioRegistroAsync);
        VigenteDesdePolitica = DateOnly.FromDateTime(canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        BuscadorSocioRegistro.PropertyChanged += AlCambiarTextoSocioRegistro;
        AutorizacionesExternasDisponibles.Add(new OpcionDocumentalCatalogo(string.Empty, "Sin autorización externa"));
        AutorizacionPoliticaSeleccionada = AutorizacionesExternasDisponibles[0];
        PoliticasSesion.Add(new OpcionDocumentalCatalogo(string.Empty, "Otra política (ingresar referencia)"));
        PoliticaSesionSeleccionada = PoliticasSesion[0];
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        await CargarAutorizacionesExternasAsync(ct);
    }

    public IReadOnlyList<string> TiposIdentificacionBusqueda { get; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda;
    public ObservableCollection<OpcionDocumentalCatalogo> AutorizacionesExternasDisponibles { get; } = [];
    public ObservableCollection<OpcionDocumentalCatalogo> DocumentosExpedienteDisponibles { get; } = [];
    public ObservableCollection<OpcionDocumentalCatalogo> PoliticasSesion { get; } = [];

    [ObservableProperty] public partial OpcionDocumentalCatalogo? PoliticaSesionSeleccionada { get; set; }

    public bool PoliticaSinSeleccionSesion => PoliticaSesionSeleccionada is null || string.IsNullOrEmpty(PoliticaSesionSeleccionada.Id);

    partial void OnPoliticaSesionSeleccionadaChanged(OpcionDocumentalCatalogo? value)
    {
        OnPropertyChanged(nameof(PoliticaSinSeleccionSesion));
        if (value is { Id.Length: > 0 })
        {
            PoliticaIdVersion = value.Id;
        }
        else if (value is { Id.Length: 0 })
        {
            PoliticaIdVersion = string.Empty;
        }
    }

    [ObservableProperty] public partial string TipoIdentificacionSocioBusqueda { get; set; } = "Cédula";
    [ObservableProperty] public partial string IdentificacionSocioBusqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenSocioExpediente { get; private set; } = string.Empty;
    [ObservableProperty] public partial OpcionDocumentalCatalogo? AutorizacionPoliticaSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionDocumentalCatalogo? DocumentoOrigenSeleccionado { get; set; }

    partial void OnAutorizacionPoliticaSeleccionadaChanged(OpcionDocumentalCatalogo? value)
    {
        if (value is not null)
        {
            AutorizacionPoliticaId = value.Id;
        }
    }

    partial void OnDocumentoOrigenSeleccionadoChanged(OpcionDocumentalCatalogo? value)
    {
        if (value is { Id.Length: > 0 })
        {
            DocumentoOrigenId = value.Id;
        }
    }

    public BuscadorSocioPredictivoViewModel BuscadorSocio { get; }
    public BuscadorSocioPredictivoViewModel BuscadorSocioRegistro { get; }

    public bool ConsultaEsSocio => EntidadTipoConsulta == "SOCIO";
    public bool RegistroEsSocio => EntidadTipoRegistro == "SOCIO";

    private long _revisionEntidad;
    private bool _seleccionandoSocio;
    private string? _textoSocioConfirmado;
    private string? _textoSocioRegistroConfirmado;
    private CancellationTokenSource? _busquedaSocio;
    private CancellationTokenSource? _consultaSocio;
    private Task _consultaExpedienteEnCurso = Task.CompletedTask;

    private async Task SeleccionarSocioAsync(OpcionBusquedaSocio socio)
    {
        if (UsuarioActualId is null || string.IsNullOrWhiteSpace(socio.SocioId))
        {
            return;
        }

        _busquedaSocio?.Cancel();
        _textoSocioConfirmado = socio.Etiqueta;
        _revisionEntidad++;
        _seleccionandoSocio = true;
        try
        {
            BuscadorSocio.Texto = socio.Etiqueta;
            EntidadTipoConsulta = "SOCIO";
            EntidadIdConsulta = socio.SocioId;
            ResumenSocioExpediente = $"{socio.NombreCompleto} · {socio.Identificacion}";
        }
        finally
        {
            _seleccionandoSocio = false;
        }

        _consultaSocio?.Cancel();
        ListarExpedienteCommand.Cancel();
        using var consulta = new CancellationTokenSource();
        _consultaSocio = consulta;
        try
        {
            await ConsultarExpedienteAsync(consulta.Token);
        }
        finally
        {
            if (ReferenceEquals(_consultaSocio, consulta))
            {
                _consultaSocio = null;
            }
        }
    }

    private Task SeleccionarSocioRegistroAsync(OpcionBusquedaSocio socio)
    {
        if (UsuarioActualId is null || string.IsNullOrWhiteSpace(socio.SocioId))
        {
            return Task.CompletedTask;
        }

        _textoSocioRegistroConfirmado = socio.Etiqueta;
        _seleccionandoSocio = true;
        try
        {
            BuscadorSocioRegistro.Texto = socio.Etiqueta;
            EntidadIdRegistro = socio.SocioId;
        }
        finally
        {
            _seleccionandoSocio = false;
        }

        return Task.CompletedTask;
    }

    private void AlCambiarTextoSocioRegistro(object? sender, PropertyChangedEventArgs e)
    {
        if (!_seleccionandoSocio && e.PropertyName == nameof(BuscadorSocioPredictivoViewModel.Texto)
            && !string.Equals(BuscadorSocioRegistro.Texto, _textoSocioRegistroConfirmado, StringComparison.Ordinal))
        {
            _textoSocioRegistroConfirmado = null;
            LimpiarSocioRegistro();
        }
    }

    private void LimpiarSocioRegistro()
    {
        if (EntidadTipoRegistro == "SOCIO")
        {
            EntidadIdRegistro = string.Empty;
        }
    }

    private Task BuscarTextoSocioRegistroAsync(string texto)
    {
        if (!_seleccionandoSocio && !string.Equals(BuscadorSocioRegistro.Texto, _textoSocioRegistroConfirmado, StringComparison.Ordinal))
        {
            LimpiarSocioRegistro();
        }

        return Task.CompletedTask;
    }

    private Task BuscarTextoSocioAsync(string texto) => BuscarSocioAsync(texto);

    private async Task BuscarSocioAsync(string texto)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        var buscador = BuscadorSocio;
        if (!string.Equals(buscador.Texto.Trim(), texto, StringComparison.Ordinal))
        {
            return;
        }

        _busquedaSocio?.Cancel();
        using var origen = new CancellationTokenSource();
        _busquedaSocio = origen;
        var version = VersionSesion;
        var token = origen.Token;
        try
        {
            if (string.IsNullOrWhiteSpace(texto) || texto.Length > 200)
            {
                AvisarError("Seleccione un socio de la lista desplegable.");
                return;
            }

            using var llamada = Canal.ClienteConSesionFijada<ServicioSocios.ServicioSociosClient>().ListarPadronSociosAsync(
                new ListarPadronSociosSolicitud { Busqueda = texto.Trim(), Pagina = 1, TamanoPagina = 2 },
                deadline: Plazo(5), cancellationToken: token);
            var respuesta = await llamada.ResponseAsync;
            if (token.IsCancellationRequested || !EsSesionVigente(version)
                || !string.Equals(buscador.Texto.Trim(), texto, StringComparison.Ordinal))
            {
                return;
            }

            if (!respuesta.Exito)
            {
                AvisarError("No se pudo buscar el socio. Intente nuevamente.");
                return;
            }

            if (respuesta.TotalRegistros == 1 && respuesta.Socios.Count == 1)
            {
                var socio = OpcionBusquedaSocio.DesdePadron(respuesta.Socios[0]);
                await SeleccionarSocioAsync(socio);
            }
            else
            {
                AvisarError(respuesta.Socios.Count == 0
                    ? "No se encontró ningún socio con ese criterio."
                    : "Seleccione un socio de la lista desplegable.");
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (RpcException) when (!token.IsCancellationRequested)
        {
            if (EsSesionVigente(version))
            {
                AvisarError("No se pudo buscar el socio. Intente nuevamente.");
            }
        }
        catch (RpcException) when (token.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_busquedaSocio, origen))
            {
                _busquedaSocio = null;
            }
        }
    }

    private void AlCambiarTextoSocio(object? sender, PropertyChangedEventArgs e)
    {
        if (!_seleccionandoSocio && e.PropertyName == nameof(BuscadorSocioPredictivoViewModel.Texto)
            && !string.Equals(BuscadorSocio.Texto, _textoSocioConfirmado, StringComparison.Ordinal))
        {
            _busquedaSocio?.Cancel();
            _consultaSocio?.Cancel();
            _textoSocioConfirmado = null;
            LimpiarSocio();
        }
    }

    private void LimpiarSocio()
    {
        _revisionEntidad++;
        ResumenSocioExpediente = string.Empty;
        if (EntidadTipoConsulta == "SOCIO")
        {
            EntidadIdConsulta = string.Empty;
        }

        LimpiarDocumentos();
    }

    private void LimpiarDocumentos()
    {
        DocumentosExpedienteDisponibles.Clear();
        DocumentoOrigenSeleccionado = null;
        DocumentoOrigenId = string.Empty;
        TablaDocumentos.Cargar([]);
    }

    partial void OnEntidadTipoConsultaChanged(string value)
    {
        _revisionEntidad++;
        if (!_seleccionandoSocio)
        {
            _busquedaSocio?.Cancel();
            _consultaSocio?.Cancel();
            _textoSocioConfirmado = null;
        }
        OnPropertyChanged(nameof(ConsultaEsSocio));
        if (!_seleccionandoSocio)
        {
            BuscadorSocio.Texto = string.Empty;
            ResumenSocioExpediente = string.Empty;
        }
        EntidadIdConsulta = string.Empty;
        LimpiarDocumentos();
    }

    partial void OnEntidadIdConsultaChanged(string value)
    {
        _revisionEntidad++;
        LimpiarDocumentos();
    }

    partial void OnEntidadTipoRegistroChanged(string value)
    {
        if (!_seleccionandoSocio)
        {
            _textoSocioRegistroConfirmado = null;
        }
        OnPropertyChanged(nameof(RegistroEsSocio));
        EntidadIdRegistro = string.Empty;
        BuscadorSocioRegistro.Texto = string.Empty;
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        _busquedaSocio?.Cancel();
        _consultaSocio?.Cancel();
        ListarExpedienteCommand.Cancel();
        _textoSocioConfirmado = _textoSocioRegistroConfirmado = null;
        _revisionEntidad++;
        BuscadorSocio.Texto = string.Empty;
        BuscadorSocioRegistro.Texto = string.Empty;
        LimpiarSocioRegistro();
        LimpiarSocio();
        EntidadIdConsulta = string.Empty;
        EntidadIdRegistro = string.Empty;
        AutorizacionPoliticaId = string.Empty;
        PoliticasSesion.Clear();
        PoliticasSesion.Add(new OpcionDocumentalCatalogo(string.Empty, "Otra política (ingresar referencia)"));
        PoliticaSesionSeleccionada = PoliticasSesion[0];
        PoliticaIdVersion = string.Empty;
        AutorizacionesExternasDisponibles.Clear();
        AutorizacionesExternasDisponibles.Add(new OpcionDocumentalCatalogo(string.Empty, "Sin autorización externa"));
        AutorizacionPoliticaSeleccionada = AutorizacionesExternasDisponibles[0];
    }

    private async Task CargarAutorizacionesExternasAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        try
        {
            using var llamada = Cliente.ListarAutorizacionesExternasAsync(
                new ListarAutorizacionesExternasSolicitud(),
                deadline: Plazo(15),
                cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || !EsSesionVigente(version) || !respuesta.Exito)
            {
                return;
            }

            AutorizacionesExternasDisponibles.Clear();
            AutorizacionesExternasDisponibles.Add(new OpcionDocumentalCatalogo(string.Empty, "Sin autorización externa"));
            foreach (var a in respuesta.Autorizaciones)
            {
                AutorizacionesExternasDisponibles.Add(new OpcionDocumentalCatalogo(
                    a.AutorizacionId,
                    $"{a.Referencia} · {a.EmitidaPor} ({a.FechaAutorizacion})"));
            }

            AutorizacionPoliticaSeleccionada = AutorizacionesExternasDisponibles.FirstOrDefault(x => x.Id == AutorizacionPoliticaId)
                ?? AutorizacionesExternasDisponibles[0];
        }
        catch (Grpc.Core.RpcException)
        {
            // Degradación silenciosa si el perfil no tiene permiso de listar autorizaciones externas.
        }
    }

    public string Titulo => "Gestión documental financiera";
    public string Modulo => "Administración";

    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.DocumentosConsultar,
        CatalogoPermisos.DocumentosAdjuntar,
        CatalogoPermisos.InstitucionVer,
        CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
    ];

    public IReadOnlyList<string> CategoriasFinancieras { get; } = ["CEDULA", "CERTIFICADO_LABORAL", "JUSTIFICACION_INGRESOS", "COMPROBANTE_DOMICILIO", "FICHA_SOCIO", "SOLICITUD_INGRESO", "CONSENTIMIENTO_LOPDP", "CONTRATO_AHORRO", "CONTRATO_CREDITO", "PAGARE", "TABLA_AMORTIZACION", "CERTIFICADO_APORTACION", "COMPROBANTE_DEPOSITO", "COMPROBANTE_RETIRO", "COMPROBANTE_TRANSFERENCIA", "COMPROBANTE_PAGO", "COMPROBANTE_DESEMBOLSO", "COMPROBANTE_REVERSO", "COMPROBANTE_CONTABLE", "ARQUEO_CIERRE", "ESTADO_FINANCIERO", "AUTORIZACION_EXTERNA", "GARANTIA", "OTRO"];
    public IReadOnlyList<string> OrigenesDocumento { get; } = ["RECIBIDO", "GENERADO"];
    public IReadOnlyList<string> EstadosCicloDocumento { get; } = ["GENERADO", "FIRMADO", "VIGENTE", "HISTORICO", "ANULADO"];
    public IReadOnlyList<string> TiposEntidad { get; } = ["PERSONA", "SOCIO", "CUENTA_AHORRO", "CREDITO", "APORTACION", "FONDO", "TRANSACCION", "ASIENTO", "AUTORIZACION", "INSTITUCION"];
    public IReadOnlyList<string> AmbitosPolitica { get; } = ["CREDITO", "CAPTACIONES", "TESORERIA", "CONTABILIDAD", "PLA", "OPERACION", "GENERAL"];

    private IReadOnlyList<OpcionDocumentalCatalogo>? _categoriasOpciones;
    public IReadOnlyList<OpcionDocumentalCatalogo> CategoriasOpciones => _categoriasOpciones ??= Opciones(CategoriasFinancieras);

    private IReadOnlyList<OpcionDocumentalCatalogo>? _origenesOpciones;
    public IReadOnlyList<OpcionDocumentalCatalogo> OrigenesOpciones => _origenesOpciones ??= Opciones(OrigenesDocumento);

    private IReadOnlyList<OpcionDocumentalCatalogo>? _estadosOpciones;
    public IReadOnlyList<OpcionDocumentalCatalogo> EstadosOpciones => _estadosOpciones ??= Opciones(EstadosCicloDocumento);

    private IReadOnlyList<OpcionDocumentalCatalogo>? _entidadesOpciones;
    public IReadOnlyList<OpcionDocumentalCatalogo> EntidadesOpciones => _entidadesOpciones ??= Opciones(TiposEntidad);

    private IReadOnlyList<OpcionDocumentalCatalogo>? _ambitosOpciones;
    public IReadOnlyList<OpcionDocumentalCatalogo> AmbitosOpciones => _ambitosOpciones ??= Opciones(AmbitosPolitica);

    private static IReadOnlyList<OpcionDocumentalCatalogo> Opciones(IReadOnlyList<string> codigos) =>
        [.. codigos.Select(c => new OpcionDocumentalCatalogo(c, Etiqueta(c)))];

    private static readonly FrozenDictionary<string, string> Etiquetas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["CEDULA"] = "Cédula",
        ["CERTIFICADO_LABORAL"] = "Certificado laboral",
        ["COMPROBANTE_DOMICILIO"] = "Comprobante de domicilio",
        ["FICHA_SOCIO"] = "Ficha de socio",
        ["PAGARE"] = "Pagaré",
        ["CONSENTIMIENTO_LOPDP"] = "Consentimiento LOPDP",
        ["AUTORIZACION_EXTERNA"] = "Autorización externa",
        ["AUTORIZACION"] = "Autorización",
        ["JUSTIFICACION_INGRESOS"] = "Justificación de ingresos",
        ["SOLICITUD_INGRESO"] = "Solicitud de ingreso",
        ["CONTRATO_AHORRO"] = "Contrato de ahorro",
        ["CONTRATO_CREDITO"] = "Contrato de crédito",
        ["TABLA_AMORTIZACION"] = "Tabla de amortización",
        ["CERTIFICADO_APORTACION"] = "Certificado de aportación",
        ["COMPROBANTE_DEPOSITO"] = "Comprobante de depósito",
        ["COMPROBANTE_RETIRO"] = "Comprobante de retiro",
        ["COMPROBANTE_TRANSFERENCIA"] = "Comprobante de transferencia",
        ["COMPROBANTE_PAGO"] = "Comprobante de pago",
        ["COMPROBANTE_DESEMBOLSO"] = "Comprobante de desembolso",
        ["COMPROBANTE_REVERSO"] = "Comprobante de reverso",
        ["COMPROBANTE_CONTABLE"] = "Comprobante contable",
        ["ARQUEO_CIERRE"] = "Arqueo y cierre",
        ["ESTADO_FINANCIERO"] = "Estado financiero",
        ["GARANTIA"] = "Garantía",
        ["CUENTA_AHORRO"] = "Cuenta de ahorro",
        ["CREDITO"] = "Crédito",
        ["APORTACION"] = "Aportación",
        ["TRANSACCION"] = "Transacción",
        ["INSTITUCION"] = "Institución",
        ["TESORERIA"] = "Tesorería",
        ["OPERACION"] = "Operación",
        ["PLA"] = "Prevención de lavado",
        ["HISTORICO"] = "Histórico",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public static string Etiqueta(string codigo) =>
        Etiquetas.TryGetValue(codigo, out var etiqueta) ? etiqueta : FormatosOperativos.HumanizarCodigo(codigo);

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public TablaTextoViewModel TablaDocumentos { get; } = new("N.º DOCUMENTO", "CATEGORÍA", "ORIGEN", "ESTADO", "FECHA DE REGISTRO");

    [ObservableProperty] public partial int IndicePestana { get; set; }

    // --- Tab 0: Expediente y documentos financieros ---
    [ObservableProperty] public partial string EntidadTipoConsulta { get; set; } = "SOCIO";
    [ObservableProperty] public partial string EntidadIdConsulta { get; set; } = string.Empty;

    [ObservableProperty] public partial string ArchivoIdRegistro { get; set; } = string.Empty;
    [ObservableProperty] public partial string CategoriaFinanciera { get; set; } = "CONTRATO_CREDITO";
    [ObservableProperty] public partial string OrigenDocumento { get; set; } = "RECIBIDO";
    [ObservableProperty] public partial string EstadoCicloDocumento { get; set; } = "VIGENTE";
    [ObservableProperty] public partial string EntidadTipoRegistro { get; set; } = "CREDITO";
    [ObservableProperty] public partial string EntidadIdRegistro { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroDocumento { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlantillaVersion { get; set; } = string.Empty;

    [ObservableProperty] public partial string DocumentoOrigenId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoArchivoFirmadoId { get; set; } = string.Empty;

    // --- Tab 1: Políticas institucionales ---
    [ObservableProperty] public partial string CodigoPolitica { get; set; } = string.Empty;
    [ObservableProperty] public partial string AmbitoPolitica { get; set; } = "CREDITO";
    [ObservableProperty] public partial string NombrePolitica { get; set; } = string.Empty;
    [ObservableProperty] public partial string PoliticaIdVersion { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteDesdePolitica { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteHastaPolitica { get; set; } = string.Empty;
    [ObservableProperty] public partial string AutorizacionPoliticaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArchivoPoliticaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCambiosPolitica { get; set; } = string.Empty;

    protected override void AlLiberar()
    {
        _busquedaSocio?.Cancel();
        _consultaSocio?.Cancel();
        ListarExpedienteCommand.Cancel();
        BuscadorSocio.PropertyChanged -= AlCambiarTextoSocio;
        BuscadorSocioRegistro.PropertyChanged -= AlCambiarTextoSocioRegistro;
        base.AlLiberar();
    }

    [RelayCommand]
    private Task ListarExpedienteAsync(CancellationToken ct) => ConsultarExpedienteAsync(ct);

    private Task ConsultarExpedienteAsync(CancellationToken ct, bool avisarResultado = true)
    {
        var anterior = _consultaExpedienteEnCurso;
        var revision = _revisionEntidad;
        var version = VersionSesion;
        var actual = ConsultarEnOrdenAsync(anterior, revision, version, avisarResultado, ct);
        _consultaExpedienteEnCurso = actual;
        return actual;
    }

    private async Task ConsultarEnOrdenAsync(Task anterior, long revision, int version, bool avisarResultado, CancellationToken ct)
    {
        try
        {
            await anterior.WaitAsync(ct);
        }
        catch (OperationCanceledException) when (anterior.IsCanceled && !ct.IsCancellationRequested)
        {
            // Una consulta anterior cancelada no impide consultar la selección vigente.
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }

        if (ct.IsCancellationRequested || revision != _revisionEntidad || !EsSesionVigente(version))
        {
            return;
        }

        await EjecutarConsultaExpedienteAsync(avisarResultado, ct);
    }

    private Task EjecutarConsultaExpedienteAsync(bool avisarResultado, CancellationToken ct)
    {
        if (!TiposEntidad.Contains(EntidadTipoConsulta) || !Guid.TryParse(EntidadIdConsulta.Trim(), out _))
        {
            AvisarError(ConsultaEsSocio
                ? "Seleccione un socio en el buscador para consultar su expediente."
                : "Seleccione el tipo de entidad e ingrese una referencia técnica válida para consultar el expediente.");
            return Task.CompletedTask;
        }

        var revision = _revisionEntidad;
        return LeerAsync(
            token => Cliente.ListarExpedienteDocumentoFinancieroAsync(
                new ListarExpedienteDocumentoFinancieroSolicitud
                {
                    EntidadTipo = EntidadTipoConsulta.Trim(),
                    EntidadId = EntidadIdConsulta.Trim(),
                },
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                if (revision != _revisionEntidad)
                {
                    return;
                }

                TablaDocumentos.Cargar(r.Documentos.Select(static d => new FilaTexto(
                    string.IsNullOrWhiteSpace(d.NumeroDocumento) ? "Sin número" : d.NumeroDocumento,
                    Etiqueta(d.CategoriaFinanciera),
                    Etiqueta(d.Origen),
                    Etiqueta(d.EstadoCiclo),
                    d.RegistradoEnUtc)));
                DocumentosExpedienteDisponibles.Clear();
                foreach (var d in r.Documentos)
                {
                    var etiqueta = string.IsNullOrWhiteSpace(d.NumeroDocumento)
                        ? $"{Etiqueta(d.CategoriaFinanciera)} · {Etiqueta(d.EstadoCiclo)}"
                        : $"{d.NumeroDocumento} · {Etiqueta(d.CategoriaFinanciera)} ({Etiqueta(d.EstadoCiclo)})";
                    DocumentosExpedienteDisponibles.Add(new OpcionDocumentalCatalogo(d.DocumentoId, etiqueta));
                }

                if (DocumentosExpedienteDisponibles.Count > 0)
                {
                    DocumentoOrigenSeleccionado = DocumentosExpedienteDisponibles.FirstOrDefault(x => x.Id == DocumentoOrigenId)
                        ?? DocumentosExpedienteDisponibles[0];
                }

                if (avisarResultado)
                {
                    AvisarExito($"Expediente consultado: {r.Documentos.Count} documento(s) encontrado(s).");
                }
            },
            "No se pudo consultar el expediente documental.",
            ct);
    }

    [RelayCommand]
    private async Task RegistrarDocumentoAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(ArchivoIdRegistro.Trim(), out _)
            || !Guid.TryParse(EntidadIdRegistro.Trim(), out _)
            || !CategoriasFinancieras.Contains(CategoriaFinanciera)
            || !OrigenesDocumento.Contains(OrigenDocumento)
            || !EstadosCicloDocumento.Contains(EstadoCicloDocumento)
            || !TiposEntidad.Contains(EntidadTipoRegistro))
        {
            AvisarError(RegistroEsSocio
                ? "Seleccione un socio e ingrese una referencia válida de archivo digital para registrar el documento."
                : "Ingrese referencias técnicas válidas de archivo digital y entidad asociada para registrar el documento.");
            return;
        }

        var confirmado = false;
        await EscribirAsync(
            "documentos.registrar_financiero",
            (cmdId, token) => Cliente.RegistrarDocumentoFinancieroAsync(
                new RegistrarDocumentoFinancieroSolicitud
                {
                    ComandoId = cmdId,
                    ArchivoId = ArchivoIdRegistro.Trim(),
                    CategoriaFinanciera = CategoriaFinanciera,
                    Origen = OrigenDocumento,
                    EstadoCiclo = EstadoCicloDocumento,
                    EntidadTipo = EntidadTipoRegistro,
                    EntidadId = EntidadIdRegistro.Trim(),
                    NumeroDocumento = NumeroDocumento.Trim(),
                    PlantillaVersion = PlantillaVersion.Trim(),
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                if (r.Documento is not null)
                {
                    EntidadTipoConsulta = r.Documento.EntidadTipo;
                    EntidadIdConsulta = r.Documento.EntidadId;
                    DocumentoOrigenId = r.Documento.DocumentoId;
                }

                CerrarFormularioFlotanteAlExito();
                AvisarExito("Documento financiero registrado.");
                confirmado = true;
            },
            ct);

        if (confirmado && !string.IsNullOrWhiteSpace(EntidadIdConsulta))
        {
            await ConsultarExpedienteAsync(ct, avisarResultado: false);
        }
    }

    [RelayCommand]
    private async Task RegistrarVersionFirmadaAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(DocumentoOrigenId.Trim(), out _) || !Guid.TryParse(NuevoArchivoFirmadoId.Trim(), out _))
        {
            AvisarError("Seleccione el documento origen e ingrese una referencia válida del nuevo archivo firmado.");
            return;
        }

        var confirmado = false;
        await EscribirAsync(
            "documentos.registrar_version_firmada",
            (cmdId, token) => Cliente.RegistrarVersionFirmadaDocumentoAsync(
                new RegistrarVersionFirmadaDocumentoSolicitud
                {
                    ComandoId = cmdId,
                    DocumentoOrigenId = DocumentoOrigenId.Trim(),
                    NuevoArchivoId = NuevoArchivoFirmadoId.Trim(),
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                NuevoArchivoFirmadoId = string.Empty;
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Versión firmada registrada.");
                confirmado = true;
            },
            ct);

        if (confirmado && !string.IsNullOrWhiteSpace(EntidadIdConsulta))
        {
            await ConsultarExpedienteAsync(ct, avisarResultado: false);
        }
    }

    [RelayCommand]
    private Task RegistrarPoliticaInstitucionalAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(CodigoPolitica)
            || string.IsNullOrWhiteSpace(NombrePolitica)
            || !AmbitosPolitica.Contains(AmbitoPolitica)
            || !EsFechaIsoValida(VigenteDesdePolitica))
        {
            AvisarError("Ingrese código, nombre y fecha de vigencia (yyyy-MM-dd) para registrar la política institucional.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "politicas.registrar_institucional",
            (cmdId, token) => Cliente.RegistrarPoliticaInstitucionalAsync(
                new RegistrarPoliticaInstitucionalSolicitud
                {
                    ComandoId = cmdId,
                    Codigo = CodigoPolitica.Trim(),
                    Ambito = AmbitoPolitica,
                    Nombre = NombrePolitica.Trim(),
                    VigenteDesde = VigenteDesdePolitica.Trim(),
                    VigenteHasta = VigenteHastaPolitica.Trim(),
                    AutorizacionId = AutorizacionPoliticaId.Trim(),
                    ArchivoId = ArchivoPoliticaId.Trim(),
                    ResumenCambios = ResumenCambiosPolitica.Trim(),
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                if (r.Politica is not null)
                {
                    PoliticaIdVersion = r.Politica.PoliticaId;
                    var opcion = new OpcionDocumentalCatalogo(r.Politica.PoliticaId, $"{CodigoPolitica.Trim()} · {NombrePolitica.Trim()}");
                    if (!PoliticasSesion.Any(p => p.Id == opcion.Id))
                    {
                        PoliticasSesion.Add(opcion);
                    }
                    PoliticaSesionSeleccionada = PoliticasSesion.First(p => p.Id == opcion.Id);
                }

                AvisarExito($"Política institucional registrada: {r.Politica?.Codigo ?? CodigoPolitica} (v{r.Politica?.NumeroVersion ?? 1}).");
            },
            ct);
    }

    [RelayCommand]
    private Task RegistrarVersionPoliticaAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(PoliticaIdVersion.Trim(), out _) || !EsFechaIsoValida(VigenteDesdePolitica))
        {
            AvisarError("Seleccione una política o ingrese una referencia técnica válida y fecha de vigencia para registrar la nueva versión.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "politicas.registrar_version",
            (cmdId, token) => Cliente.RegistrarVersionPoliticaAsync(
                new RegistrarVersionPoliticaSolicitud
                {
                    ComandoId = cmdId,
                    PoliticaId = PoliticaIdVersion.Trim(),
                    VigenteDesde = VigenteDesdePolitica.Trim(),
                    VigenteHasta = VigenteHastaPolitica.Trim(),
                    AutorizacionId = AutorizacionPoliticaId.Trim(),
                    ArchivoId = ArchivoPoliticaId.Trim(),
                    ResumenCambios = ResumenCambiosPolitica.Trim(),
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r => AvisarExito($"Nueva versión registrada: v{r.Version?.NumeroVersion ?? 0} vigente desde {r.Version?.VigenteDesde}."),
            ct);
    }

    private static bool EsFechaIsoValida(string? texto) =>
        !string.IsNullOrWhiteSpace(texto)
        && DateOnly.TryParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    [RelayCommand]
    private void AbrirModalRegistrarDocumento()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        AbrirModalFlotante(new FormularioDocumentoFinanciero(this), 680);
    }

    [RelayCommand]
    private void AbrirModalVersionFirmada()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        AbrirModalFlotante(new FormularioVersionFirmadaDocumento(this), 620);
    }
}

public sealed record FormularioDocumentoFinanciero(PantallaGestionDocumentalViewModel Pantalla);

public sealed record FormularioVersionFirmadaDocumento(PantallaGestionDocumentalViewModel Pantalla);
