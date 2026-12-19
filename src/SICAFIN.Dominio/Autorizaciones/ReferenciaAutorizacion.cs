using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Autorizaciones;

/// <summary>
/// Referencia de una decisión institucional tomada fuera de SICAFIN (acta, oficio, resolución externa)
/// vinculable con integridad referencial a admisiones, créditos, productos y cierres sin exigir
/// gestión interna de asambleas, quórum ni dignatarios (<c>aut_referencia_autorizacion</c>).
/// </summary>
public sealed class ReferenciaAutorizacion
{
    private ReferenciaAutorizacion(
        Guid autorizacionId,
        string referencia,
        DateOnly? fechaAutorizacion,
        string? emitidaPor,
        Guid? documentoId,
        string? observacion,
        Guid registradoPor,
        DateTimeOffset registradoEn)
    {
        AutorizacionId = autorizacionId;
        Referencia = referencia;
        FechaAutorizacion = fechaAutorizacion;
        EmitidaPor = emitidaPor;
        DocumentoId = documentoId;
        Observacion = observacion;
        RegistradoPor = registradoPor;
        RegistradoEn = registradoEn;
    }

    public Guid AutorizacionId { get; }
    public string Referencia { get; }
    public DateOnly? FechaAutorizacion { get; }
    public string? EmitidaPor { get; }
    public Guid? DocumentoId { get; }
    public string? Observacion { get; }
    public Guid RegistradoPor { get; }
    public DateTimeOffset RegistradoEn { get; }

    /// <summary>Crea y valida una nueva referencia de autorización externa.</summary>
    public static Resultado<ReferenciaAutorizacion> Crear(
        Guid autorizacionId,
        string referencia,
        DateOnly? fechaAutorizacion,
        string? emitidaPor,
        Guid? documentoId,
        string? observacion,
        Guid registradoPor,
        DateTimeOffset registradoEn)
    {
        if (autorizacionId == Guid.Empty)
        {
            return Error.Funcional("E-AUT-ID-INVALIDO", "El identificador de la autorización es obligatorio.");
        }

        var refVal = TextoObligatorio.Validar(referencia, 200, "E-AUT-REFERENCIA-REQUERIDA", "referencia de autorización");
        if (refVal.EsFallo)
        {
            return refVal.Error;
        }

        var emitidaLimpia = string.IsNullOrWhiteSpace(emitidaPor) ? null : emitidaPor.Trim();
        if (emitidaLimpia is { Length: > 200 })
        {
            return Error.Funcional("E-AUT-EMISOR-LARGO", "El emisor de la autorización no puede superar 200 caracteres.");
        }

        var obsLimpia = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
        if (obsLimpia is { Length: > 500 })
        {
            return Error.Funcional("E-AUT-OBS-LARGA", "La observación de la autorización no puede superar 500 caracteres.");
        }

        if (documentoId is { } doc && doc == Guid.Empty)
        {
            return Error.Funcional("E-AUT-DOCUMENTO-INVALIDO", "El documento adjunto de autorización no es válido.");
        }

        if (registradoPor == Guid.Empty)
        {
            return Error.Funcional("E-AUT-ACTOR-INVALIDO", "El usuario que registra la autorización es obligatorio.");
        }

        return new ReferenciaAutorizacion(
            autorizacionId,
            refVal.Valor,
            fechaAutorizacion,
            emitidaLimpia,
            documentoId,
            obsLimpia,
            registradoPor,
            registradoEn);
    }

    /// <summary>Reconstruye una referencia de autorización persistida.</summary>
    public static ReferenciaAutorizacion Reconstruir(
        Guid autorizacionId,
        string referencia,
        DateOnly? fechaAutorizacion,
        string? emitidaPor,
        Guid? documentoId,
        string? observacion,
        Guid registradoPor,
        DateTimeOffset registradoEn) =>
        new(
            autorizacionId,
            referencia,
            fechaAutorizacion,
            emitidaPor,
            documentoId,
            observacion,
            registradoPor,
            registradoEn);
}
