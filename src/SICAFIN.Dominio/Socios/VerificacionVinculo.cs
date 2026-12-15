using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Socios;

/// <summary>
/// Verificación documentada del vínculo común de un socio (<c>per_verificacion_vinculo</c>).
/// </summary>
public sealed class VerificacionVinculo
{
    /// <summary>Longitud máxima de <c>per_verificacion_vinculo.evidencia</c>.</summary>
    public const int LongitudMaximaEvidencia = 2000;

    private VerificacionVinculo(
        Guid verificacionVinculoId,
        Guid socioId,
        Guid vinculoId,
        string evidencia,
        Guid? archivoId,
        Guid? certificadoPor,
        DateOnly fecha,
        DateOnly proximaRevision,
        Guid? certificadoPorUsuarioId = null,
        Guid? solicitudArchivoId = null)
    {
        VerificacionVinculoId = verificacionVinculoId;
        SocioId = socioId;
        VinculoId = vinculoId;
        Evidencia = evidencia;
        ArchivoId = archivoId;
        SolicitudArchivoId = solicitudArchivoId;
        CertificadoPor = certificadoPor;
        CertificadoPorUsuarioId = certificadoPorUsuarioId;
        Fecha = fecha;
        ProximaRevision = proximaRevision;
    }

    /// <summary>Identificador único de la verificación (<c>per_verificacion_vinculo.verificacion_vinculo_id</c>).</summary>
    public Guid VerificacionVinculoId { get; }

    /// <summary>Identificador del socio verificado.</summary>
    public Guid SocioId { get; }

    /// <summary>Identificador del vínculo común institucional (<c>reg_vinculo_comun.vinculo_id</c>).</summary>
    public Guid VinculoId { get; }

    /// <summary>Descripción de evidencia y referencia documental de la solicitud.</summary>
    public string Evidencia { get; }

    /// <summary>Respaldo digital archivado de la evidencia (<c>cmp_archivo_digital.archivo_id</c>).</summary>
    public Guid? ArchivoId { get; }

    /// <summary>Respaldo digital de la solicitud firmada (<c>cmp_archivo_digital.archivo_id</c>).</summary>
    public Guid? SolicitudArchivoId { get; }

    /// <summary>Dignatario vigente que certifica la verificación cuando Gobierno está activo (<c>gob_dignatario.dignatario_id</c>).</summary>
    public Guid? CertificadoPor { get; }

    /// <summary>Usuario autenticado que certifica la verificación cuando Gobierno es externo (<c>aud_usuario.usuario_id</c>).</summary>
    public Guid? CertificadoPorUsuarioId { get; }

    /// <summary>Fecha de verificación del vínculo.</summary>
    public DateOnly Fecha { get; }

    /// <summary>Fecha límite de la próxima revisión periódica.</summary>
    public DateOnly ProximaRevision { get; }

    /// <summary>Crea una nueva verificación de vínculo común validando sus invariantes.</summary>
    public static Resultado<VerificacionVinculo> Crear(
        Guid verificacionVinculoId,
        Guid socioId,
        Guid vinculoId,
        string evidencia,
        Guid? archivoId,
        Guid? certificadoPor,
        DateOnly fecha,
        DateOnly proximaRevision,
        Guid? certificadoPorUsuarioId = null,
        Guid? solicitudArchivoId = null)
    {
        if (verificacionVinculoId == Guid.Empty || socioId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-VERIFICACION-ID",
                "El identificador de la verificación y del socio es obligatorio.");
        }

        if (vinculoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-VINCULO-REQUERIDO",
                "El identificador del vínculo común es obligatorio.");
        }

        var evidenciaLimpia = evidencia?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(evidenciaLimpia) || evidenciaLimpia.Length > LongitudMaximaEvidencia)
        {
            return Error.Funcional(
                "E-PER-EVIDENCIA-VINCULO",
                "La descripción de la evidencia del vínculo común es obligatoria y no debe superar 2000 caracteres.");
        }

        if (archivoId is { } idArchivo && idArchivo == Guid.Empty)
        {
            return Error.Funcional(
                "E-CMP-ARCHIVO-ID",
                "El identificador del archivo digital de evidencia no puede ser vacío.");
        }

        if (solicitudArchivoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CMP-ARCHIVO-ID",
                "El identificador del archivo digital de solicitud no puede ser vacío.");
        }

        if (certificadoPor == Guid.Empty || certificadoPorUsuarioId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-DIGNATARIO-CERTIFICADOR",
                "El identificador del certificador del vínculo común no puede ser vacío.");
        }

        if (certificadoPor is null && certificadoPorUsuarioId is null)
        {
            return Error.Funcional(
                "E-PER-DIGNATARIO-CERTIFICADOR",
                "Debe indicarse el dignatario o usuario autenticado que certifica el vínculo común.");
        }

        if (fecha == default || proximaRevision == default || proximaRevision < fecha)
        {
            return Error.Funcional(
                "E-PER-VINCULO-REVISION",
                "La fecha de próxima revisión del vínculo no puede ser anterior a la fecha de verificación.");
        }

        return new VerificacionVinculo(
            verificacionVinculoId,
            socioId,
            vinculoId,
            evidenciaLimpia,
            archivoId,
            certificadoPor,
            fecha,
            proximaRevision,
            certificadoPorUsuarioId,
            solicitudArchivoId);
    }

    /// <summary>Reconstruye una verificación persistida en <c>per_verificacion_vinculo</c>.</summary>
    public static VerificacionVinculo Reconstruir(
        Guid verificacionVinculoId,
        Guid socioId,
        Guid vinculoId,
        string evidencia,
        Guid? archivoId,
        Guid? certificadoPor,
        DateOnly fecha,
        DateOnly proximaRevision,
        Guid? certificadoPorUsuarioId = null,
        Guid? solicitudArchivoId = null) =>
        new(
            verificacionVinculoId,
            socioId,
            vinculoId,
            evidencia,
            archivoId,
            certificadoPor,
            fecha,
            proximaRevision,
            certificadoPorUsuarioId,
            solicitudArchivoId);
}
