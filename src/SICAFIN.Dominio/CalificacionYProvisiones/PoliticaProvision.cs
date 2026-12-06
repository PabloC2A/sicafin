using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.CalificacionYProvisiones;

/// <summary>
/// Política interna versionada de provisión asociada a una banda de calificación
/// (<c>cre_politica_provision</c>; <c>CU-D12.6</c>, <c>SCRUM-96</c>, Art. 60).
/// Refleja en el dominio la invariante de clase II del disparador <c>trg_cre_politica_provision__dentro_rango</c>.
/// </summary>
public sealed class PoliticaProvision
{
    private PoliticaProvision(
        Guid politicaProvisionId,
        Guid matrizCalificacionId,
        long pctProvision,
        Guid? resolucionId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEnUtc)
    {
        PoliticaProvisionId = politicaProvisionId;
        MatrizCalificacionId = matrizCalificacionId;
        PctProvision = pctProvision;
        ResolucionId = resolucionId;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        RegistradoEnUtc = registradoEnUtc;
    }

    public Guid PoliticaProvisionId { get; }
    public Guid MatrizCalificacionId { get; }
    public long PctProvision { get; }
    public Guid? ResolucionId { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; private set; }
    public DateTimeOffset RegistradoEnUtc { get; }

    /// <summary>
    /// Crea y valida una política de provisión verificando que el porcentaje esté dentro de la banda
    /// y que la banda se encuentre vigente a la fecha de inicio (<c>E-CRE-005</c>, <c>CA-2</c>).
    /// </summary>
    public static Resultado<PoliticaProvision> Crear(
        Guid politicaProvisionId,
        MatrizCalificacion banda,
        long pctProvision,
        Guid? resolucionId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEnUtc)
    {
        ArgumentNullException.ThrowIfNull(banda);

        if (politicaProvisionId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-POLITICA-ID", "El identificador de la política de provisión es obligatorio.");
        }

        if (resolucionId is { } res && res == Guid.Empty)
        {
            return Error.Funcional("E-CRE-POLITICA-RESOLUCION", "El identificador de la resolución aprobatoria no puede ser vacío.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional(
                "E-CRE-POLITICA-VIGENCIA",
                "La fecha de fin de vigencia no puede ser anterior a la fecha de inicio de vigencia.");
        }

        if (pctProvision < 0 || pctProvision > MatrizCalificacion.MaximoPorcentaje ||
            !banda.ContienePorcentaje(pctProvision) || !banda.EstaVigenteEn(vigenteDesde))
        {
            return Error.Funcional(
                CodigosError.Cre005,
                "El porcentaje de provisión queda fuera del rango de la banda de calificación o la banda no está vigente.");
        }

        return new PoliticaProvision(
            politicaProvisionId,
            banda.MatrizCalificacionId,
            pctProvision,
            resolucionId,
            vigenteDesde,
            vigenteHasta,
            registradoEnUtc.ToUniversalTime());
    }

    /// <summary>Rehidrata una política de provisión persistida desde SQLite.</summary>
    public static PoliticaProvision Rehidratar(
        Guid politicaProvisionId,
        Guid matrizCalificacionId,
        long pctProvision,
        Guid? resolucionId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEnUtc) =>
        new(
            politicaProvisionId,
            matrizCalificacionId,
            pctProvision,
            resolucionId,
            vigenteDesde,
            vigenteHasta,
            registradoEnUtc.ToUniversalTime());

    /// <summary>Indica si la política está vigente en la fecha consultada.</summary>
    public bool EstaVigenteEn(DateOnly fecha) =>
        fecha >= VigenteDesde && (VigenteHasta is null || fecha <= VigenteHasta.Value);

    /// <summary>Cierra la vigencia de la política sin alterar su versión histórica (<c>E-DAT-004</c>).</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004, "La vigencia de la política de provisión ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional(
                "E-CRE-POLITICA-VIGENCIA",
                "La fecha de cierre de vigencia no puede ser anterior a la fecha de inicio de vigencia.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }
}
