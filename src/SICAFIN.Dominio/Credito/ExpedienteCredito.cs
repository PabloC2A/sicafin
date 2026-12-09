using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.GestionDocumental;

using SICAFIN.Dominio.Productos;


namespace SICAFIN.Dominio.Credito;

/// <summary>Estados permitidos por <c>cre_expediente_credito.estado</c>.</summary>
public enum EstadoExpedienteCredito
{
    /// <summary>Aún faltan requisitos documentales obligatorios.</summary>
    Incompleto,

    /// <summary>Todos los requisitos documentales obligatorios están adjuntos.</summary>
    Completo,
}

/// <summary>
/// Expediente documental de una solicitud de crédito (<c>cre_expediente_credito</c>;
/// <c>SCRUM-68 / CU-D5.2</c>).
/// </summary>
public sealed class ExpedienteCredito
{
    /// <summary>Longitud máxima de la ubicación física en base de datos.</summary>
    public const int LongitudMaximaUbicacion = 200;

    private readonly List<RequisitoDocumental> _requisitos;
    private readonly List<DocumentoCredito> _documentos;

    private ExpedienteCredito(
        Guid expedienteCreditoId,
        Guid solicitudId,
        string ubicacionFisica,
        EstadoExpedienteCredito estado,
        DateOnly? fechaCierre,
        IReadOnlyList<RequisitoDocumental> requisitos,
        IReadOnlyList<DocumentoCredito> documentos,
        bool requiereGarante)
    {
        ExpedienteCreditoId = expedienteCreditoId;
        SolicitudId = solicitudId;
        UbicacionFisica = ubicacionFisica;
        Estado = estado;
        FechaCierre = fechaCierre;
        RequiereGarante = requiereGarante;
        _requisitos = [.. requisitos];
        _documentos = [.. documentos];
    }

    /// <summary>Identificador único del expediente (<c>cre_expediente_credito.expediente_credito_id</c>).</summary>
    public Guid ExpedienteCreditoId { get; }

    /// <summary>Identificador de la solicitud de crédito vinculada.</summary>
    public Guid SolicitudId { get; }

    /// <summary>Ubicación física del legajo en archivo institucional.</summary>
    public string UbicacionFisica { get; }

    /// <summary>Estado de completitud documental del expediente.</summary>
    public EstadoExpedienteCredito Estado { get; private set; }

    /// <summary>Fecha operativa en que se completaron los requisitos obligatorios, cuando aplica.</summary>
    public DateOnly? FechaCierre { get; private set; }

    /// <summary>Indica si la operación requiere documentos aplicables a garante.</summary>
    public bool RequiereGarante { get; }

    /// <summary>Catálogo completo de requisitos documentales del producto asociado.</summary>
    public IReadOnlyList<RequisitoDocumental> Requisitos => _requisitos.AsReadOnly();

    /// <summary>Documentos habilitantes adjuntados hasta el momento.</summary>
    public IReadOnlyList<DocumentoCredito> Documentos => _documentos.AsReadOnly();

    /// <summary>Crea un expediente nuevo en estado <see cref="EstadoExpedienteCredito.Incompleto"/>.</summary>
    public static Resultado<ExpedienteCredito> Crear(
        Guid expedienteCreditoId,
        Guid solicitudId,
        string ubicacionFisica,
        IReadOnlyList<RequisitoDocumental> requisitos,
        bool requiereGarante = false)
    {
        if (expedienteCreditoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-ID",
                "El identificador del expediente de crédito es obligatorio.");
        }

        if (solicitudId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito es obligatorio.");
        }

        var ubicacionLimpia = ubicacionFisica?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(ubicacionLimpia) || ubicacionLimpia.Length > LongitudMaximaUbicacion)
        {
            return Error.Funcional(
                "E-CRE-UBICACION-FISICA",
                "La ubicación física del expediente es obligatoria y no debe superar los 200 caracteres.");
        }

        ArgumentNullException.ThrowIfNull(requisitos);

        return new ExpedienteCredito(
            expedienteCreditoId,
            solicitudId,
            ubicacionLimpia,
            EstadoExpedienteCredito.Incompleto,
            fechaCierre: null,
            requisitos,
            [],
            requiereGarante);
    }

    /// <summary>Reconstruye un expediente existente desde almacenamiento confiable.</summary>
    public static ExpedienteCredito Reconstruir(
        Guid expedienteCreditoId,
        Guid solicitudId,
        string ubicacionFisica,
        EstadoExpedienteCredito estado,
        DateOnly? fechaCierre,
        IReadOnlyList<RequisitoDocumental> requisitos,
        IReadOnlyList<DocumentoCredito> documentos,
        bool requiereGarante = false)
    {
        ArgumentNullException.ThrowIfNull(requisitos);
        ArgumentNullException.ThrowIfNull(documentos);

        return new(
            expedienteCreditoId,
            solicitudId,
            ubicacionFisica,
            estado,
            fechaCierre,
            requisitos,
            documentos,
            requiereGarante);
    }

    /// <summary>Devuelve todos los requisitos documentales aplicables según si exige garante.</summary>
    public IReadOnlyList<RequisitoDocumental> RequisitosAplicables() =>
        _requisitos.Where(r => !r.AplicaGarante || RequiereGarante).ToArray();

    /// <summary>
    /// Devuelve los requisitos documentales obligatorios y aplicables que aún no cuentan con documento
    /// adjunto en el expediente (<c>ExpedienteCredito.faltantes</c>; <c>SCRUM-68</c>).
    /// </summary>
    public IReadOnlyList<RequisitoDocumental> Faltantes()
    {
        var cubiertos = _documentos
            .Where(d => d.ArchivoId != Guid.Empty)
            .Select(d => d.RequisitoDocumentalId)
            .ToHashSet();

        return _requisitos
            .Where(r => r.Obligatorio && (!r.AplicaGarante || RequiereGarante) && !cubiertos.Contains(r.RequisitoDocumentalId))
            .ToArray();
    }

    /// <summary>
    /// Adjunta un documento digital respaldado al expediente y actualiza su estado y fecha de cierre
    /// cuando todos los requisitos obligatorios aplicables quedan cubiertos.
    /// </summary>
    public Resultado<DocumentoCredito> AdjuntarDocumento(
        Guid documentoCreditoId,
        RequisitoDocumental requisito,
        TipoDocumentoCredito tipo,
        ArchivoDigital archivo,
        DateOnly fecha)
    {
        if (requisito is null)
        {
            return Error.Funcional(
                "E-CRE-REQUISITO-ID",
                "Debe especificar el requisito documental que respalda el documento.");
        }

        if (_requisitos.Count > 0 && !_requisitos.Any(r => r.RequisitoDocumentalId == requisito.RequisitoDocumentalId))
        {
            return Error.Funcional(
                "E-CRE-REQUISITO-NO-CORRESPONDE",
                "El requisito documental indicado no corresponde al producto del expediente de crédito.");
        }

        var creacion = DocumentoCredito.Crear(
            documentoCreditoId,
            ExpedienteCreditoId,
            requisito.RequisitoDocumentalId,
            tipo,
            archivo,
            fecha);

        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var documento = creacion.Valor;
        _documentos.Add(documento);

        if (Faltantes().Count == 0)
        {
            Estado = EstadoExpedienteCredito.Completo;
            FechaCierre ??= fecha;
        }
        else
        {
            Estado = EstadoExpedienteCredito.Incompleto;
            FechaCierre = null;
        }

        return documento;
    }

    /// <summary>Devuelve el literal canónico persistido en <c>cre_expediente_credito.estado</c>.</summary>
    public string EstadoComoTexto() => Estado switch
    {
        EstadoExpedienteCredito.Incompleto => "INCOMPLETO",
        EstadoExpedienteCredito.Completo => "COMPLETO",
        _ => throw new InvalidOperationException("Estado de expediente de crédito no soportado."),
    };

    /// <summary>Convierte un texto hacia <see cref="EstadoExpedienteCredito"/> sin lanzar excepciones.</summary>
    public static Resultado<EstadoExpedienteCredito> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "INCOMPLETO" => EstadoExpedienteCredito.Incompleto,
            "COMPLETO" => EstadoExpedienteCredito.Completo,
            _ => Error.Funcional(
                "E-CRE-ESTADO-EXPEDIENTE",
                "El estado del expediente de crédito indicado no es válido."),
        };
}
