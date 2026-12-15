using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>
/// Pantalla dedicada de Gestión Documental Financiera y Políticas Institucionales versionadas,
/// conectada a <see cref="ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient"/>.
/// </summary>
public sealed partial class PantallaGestionDocumentalViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaGestionDocumentalViewModel(CanalServicio canal) : base(canal)
    {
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

    public IReadOnlyList<string> CategoriasFinancieras { get; } =
    [
        "COMPROBANTE",
        "EXPEDIENTE_CREDITO",
        "PAGARE",
        "SOLICITUD_SOCIO",
        "AUTORIZACION_EXTERNA",
        "CONSENTIMIENTO_LOPDP",
        "ESTADO_FINANCIERO",
        "RESPALDO_OPERATIVO",
    ];

    public IReadOnlyList<string> OrigenesDocumento { get; } = ["RECIBIDO", "GENERADO", "EXTERNO"];
    public IReadOnlyList<string> EstadosCicloDocumento { get; } = ["BORRADOR", "EMITIDO", "VIGENTE", "FIRMADO", "ARCHIVADO"];
    public IReadOnlyList<string> TiposEntidad { get; } = ["SOCIO", "CREDITO", "CUENTA_AHORRO", "TRANSACCION", "ASIENTO", "INSTITUCION"];
    public IReadOnlyList<string> AmbitosPolitica { get; } = ["CREDITO", "AHORRO", "RIESGO", "CUMPLIMIENTO", "CONTABILIDAD", "OPERACION"];

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    public TablaTextoViewModel TablaDocumentos { get; } = new("N.º DOCUMENTO", "CATEGORÍA", "ORIGEN", "ESTADO", "ARCHIVO", "FECHA DE REGISTRO");

    [ObservableProperty] public partial int IndicePestana { get; set; }

    // --- Tab 0: Expediente y documentos financieros ---
    [ObservableProperty] public partial string EntidadTipoConsulta { get; set; } = "CREDITO";
    [ObservableProperty] public partial string EntidadIdConsulta { get; set; } = string.Empty;

    [ObservableProperty] public partial string ArchivoIdRegistro { get; set; } = string.Empty;
    [ObservableProperty] public partial string CategoriaFinanciera { get; set; } = "EXPEDIENTE_CREDITO";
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
    [ObservableProperty] public partial string VigenteDesdePolitica { get; set; } = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] public partial string VigenteHastaPolitica { get; set; } = string.Empty;
    [ObservableProperty] public partial string AutorizacionPoliticaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArchivoPoliticaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCambiosPolitica { get; set; } = string.Empty;

    [RelayCommand]
    private Task ListarExpedienteAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(EntidadTipoConsulta) || !Guid.TryParse(EntidadIdConsulta.Trim(), out _))
        {
            AvisarError("Seleccione el tipo de entidad e ingrese un identificador UUID válido para consultar el expediente.");
            return Task.CompletedTask;
        }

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
                TablaDocumentos.Cargar(r.Documentos.Select(static d => new FilaTexto(
                    string.IsNullOrWhiteSpace(d.NumeroDocumento) ? d.DocumentoId : d.NumeroDocumento,
                    d.CategoriaFinanciera,
                    d.Origen,
                    d.EstadoCiclo,
                    d.ArchivoId,
                    d.RegistradoEnUtc)));
                if (r.Documentos.Count > 0 && string.IsNullOrWhiteSpace(DocumentoOrigenId))
                {
                    DocumentoOrigenId = r.Documentos[0].DocumentoId;
                }

                AvisarExito($"Expediente consultado: {r.Documentos.Count} documento(s) encontrado(s).");
            },
            "No se pudo consultar el expediente documental.",
            ct);
    }

    [RelayCommand]
    private Task RegistrarDocumentoAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(ArchivoIdRegistro.Trim(), out _)
            || !Guid.TryParse(EntidadIdRegistro.Trim(), out _)
            || string.IsNullOrWhiteSpace(CategoriaFinanciera))
        {
            AvisarError("Ingrese UUID válidos de archivo digital y entidad asociada para registrar el documento.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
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
                    DocumentoOrigenId = r.Documento.DocumentoId;
                    EntidadTipoConsulta = r.Documento.EntidadTipo;
                    EntidadIdConsulta = r.Documento.EntidadId;
                }

                AvisarExito($"Documento financiero registrado: {r.Documento?.DocumentoId ?? NumeroDocumento}.");
                _ = ListarExpedienteAsync(CancellationToken.None);
            },
            ct);
    }

    [RelayCommand]
    private Task RegistrarVersionFirmadaAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(DocumentoOrigenId.Trim(), out _) || !Guid.TryParse(NuevoArchivoFirmadoId.Trim(), out _))
        {
            AvisarError("Ingrese UUID válidos del documento origen y del nuevo archivo firmado.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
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
                AvisarExito($"Versión firmada registrada inmutablemente: {r.Documento?.DocumentoId ?? DocumentoOrigenId}.");
                NuevoArchivoFirmadoId = string.Empty;
                if (!string.IsNullOrWhiteSpace(EntidadIdConsulta))
                {
                    _ = ListarExpedienteAsync(CancellationToken.None);
                }
            },
            ct);
    }

    [RelayCommand]
    private Task RegistrarPoliticaInstitucionalAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(CodigoPolitica)
            || string.IsNullOrWhiteSpace(NombrePolitica)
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
            AvisarError("Ingrese un ID de política válido y fecha de vigencia (yyyy-MM-dd) para registrar la nueva versión.");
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
}
