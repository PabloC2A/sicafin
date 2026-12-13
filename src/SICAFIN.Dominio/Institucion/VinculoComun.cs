using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Institucion;

/// <summary>Tipos de vínculo común admitidos por <c>reg_vinculo_comun.tipo</c>.</summary>
public enum TipoVinculoComun
{
    /// <summary>Vínculo territorial propio de caja comunal (SEPS-2025-0148 Art. 4).</summary>
    Geografico,

    /// <summary>Vínculo gremial para caja de ahorro.</summary>
    Gremio,

    /// <summary>Vínculo institucional para caja de ahorro.</summary>
    Institucion,

    /// <summary>Vínculo por empleador común para caja de ahorro.</summary>
    Empleador,

    /// <summary>Vínculo familiar para caja de ahorro.</summary>
    Familiar,

    /// <summary>Vínculo barrial para caja de ahorro.</summary>
    Barrial,

    /// <summary>Vínculo de cooperativa no AyC.</summary>
    CooperativaNoAyc,
}

/// <summary>
/// Vínculo común con vigencia histórica de la institución (<c>reg_vinculo_comun</c>;
/// SEPS-2025-0148 Arts. 4 y 5).
/// </summary>
public sealed class VinculoComun
{
    private VinculoComun(
        Guid vinculoId,
        Guid institucionId,
        TipoVinculoComun tipo,
        string? entidadReferencia,
        string documentoLegal,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        VinculoId = vinculoId;
        InstitucionId = institucionId;
        Tipo = tipo;
        EntidadReferencia = entidadReferencia;
        DocumentoLegal = documentoLegal;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
    }

    /// <summary>Identificador único del vínculo (<c>reg_vinculo_comun.vinculo_id</c>).</summary>
    public Guid VinculoId { get; }

    /// <summary>Identificador de la institución asociada.</summary>
    public Guid InstitucionId { get; }

    /// <summary>Tipo de vínculo común.</summary>
    public TipoVinculoComun Tipo { get; }

    /// <summary>Entidad, gremio o comunidad de referencia cuando aplica.</summary>
    public string? EntidadReferencia { get; }

    /// <summary>Documento legal que respalda el vínculo común.</summary>
    public string DocumentoLegal { get; }

    /// <summary>Fecha de inicio de vigencia del vínculo.</summary>
    public DateOnly VigenteDesde { get; }

    /// <summary>Fecha de cierre de vigencia, o <c>null</c> mientras sigue vigente.</summary>
    public DateOnly? VigenteHasta { get; private set; }

    /// <summary>
    /// Crea un vínculo común verificando compatibilidad estricta con el tipo de entidad de la caja
    /// (<c>E-REG-002</c>).
    /// </summary>
    public static Resultado<VinculoComun> Crear(
        Guid vinculoId,
        Guid institucionId,
        TipoEntidadInstitucion tipoEntidad,
        TipoVinculoComun tipo,
        string? entidadReferencia,
        string documentoLegal,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null)
    {
        if (vinculoId == Guid.Empty)
        {
            return Error.Funcional("E-REG-VINCULO-ID", "El identificador del vínculo común es obligatorio.");
        }

        if (institucionId == Guid.Empty)
        {
            return Error.Funcional("E-REG-INSTITUCION-ID", "El vínculo común debe asociarse a una institución válida.");
        }

        if (!EsCompatible(tipoEntidad, tipo))
        {
            return Error.Funcional(
                CodigosError.Reg002,
                tipoEntidad == TipoEntidadInstitucion.Comunal
                    ? "Una caja comunal solo admite vínculo común geográfico (SEPS-2025-0148 Art. 4)."
                    : "Una caja de ahorro requiere vínculo gremial, institucional, laboral, familiar, barrial o cooperativa no AyC (SEPS-2025-0148 Art. 5).");
        }

        var referenciaLimpia = entidadReferencia?.Trim();
        if (string.IsNullOrEmpty(referenciaLimpia))
        {
            referenciaLimpia = null;
        }
        else if (referenciaLimpia.Length > 200)
        {
            return Error.Funcional(
                "E-REG-REFERENCIA-VINCULO",
                "La entidad de referencia del vínculo no debe superar los 200 caracteres.");
        }

        var documentoLimpio = documentoLegal?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(documentoLimpio) || documentoLimpio.Length > 200)
        {
            return Error.Funcional(
                "E-REG-DOCUMENTO-VINCULO",
                "El documento legal que respalda el vínculo común es obligatorio y no debe superar los 200 caracteres.");
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional("E-REG-VIGENCIA-DESDE", "La fecha de inicio de vigencia del vínculo es obligatoria.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional(
                "E-REG-VIGENCIA-INVALIDA",
                "La fecha de fin de vigencia no puede ser anterior al inicio del vínculo.");
        }

        return new VinculoComun(
            vinculoId,
            institucionId,
            tipo,
            referenciaLimpia,
            documentoLimpio,
            vigenteDesde,
            vigenteHasta);
    }

    /// <summary>Reconstruye un vínculo común desde almacenamiento confiable.</summary>
    public static VinculoComun Reconstruir(
        Guid vinculoId,
        Guid institucionId,
        TipoVinculoComun tipo,
        string? entidadReferencia,
        string documentoLegal,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta) =>
        new(
            vinculoId,
            institucionId,
            tipo,
            entidadReferencia,
            documentoLegal,
            vigenteDesde,
            vigenteHasta);

    /// <summary>
    /// Cierra la vigencia del vínculo común anterior antes de registrar el nuevo
    /// (<c>VinculoComun.cerrarVigencia</c>; Flujo 1b).
    /// </summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(
                CodigosError.Dat004,
                "La vigencia del vínculo común ya fue cerrada previamente.");
        }

        if (fechaCierre == default || fechaCierre < VigenteDesde)
        {
            return Error.Funcional(
                "E-REG-VIGENCIA-INVALIDA",
                "La fecha de cierre no puede ser anterior a la fecha de inicio del vínculo.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    /// <summary>Convierte texto canónico hacia <see cref="TipoVinculoComun"/>.</summary>
    public static Resultado<TipoVinculoComun> ParsearTipo(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "GEOGRAFICO" => TipoVinculoComun.Geografico,
            "GREMIO" => TipoVinculoComun.Gremio,
            "INSTITUCION" => TipoVinculoComun.Institucion,
            "EMPLEADOR" => TipoVinculoComun.Empleador,
            "FAMILIAR" => TipoVinculoComun.Familiar,
            "BARRIAL" => TipoVinculoComun.Barrial,
            "COOPERATIVA_NO_AYC" => TipoVinculoComun.CooperativaNoAyc,
            _ => Error.Funcional("E-REG-TIPO-VINCULO", "El tipo de vínculo común indicado no es válido."),
        };

    /// <summary>Devuelve el literal SQLite de <see cref="Tipo"/>.</summary>
    public string TipoComoTexto() => Tipo switch
    {
        TipoVinculoComun.Geografico => "GEOGRAFICO",
        TipoVinculoComun.Gremio => "GREMIO",
        TipoVinculoComun.Institucion => "INSTITUCION",
        TipoVinculoComun.Empleador => "EMPLEADOR",
        TipoVinculoComun.Familiar => "FAMILIAR",
        TipoVinculoComun.Barrial => "BARRIAL",
        TipoVinculoComun.CooperativaNoAyc => "COOPERATIVA_NO_AYC",
        _ => throw new InvalidOperationException("Tipo de vínculo común no soportado."),
    };

    public static bool EsCompatible(TipoEntidadInstitucion tipoEntidad, TipoVinculoComun tipo) =>
        Enum.IsDefined(tipoEntidad) && Enum.IsDefined(tipo)
        && (tipoEntidad == TipoEntidadInstitucion.Comunal) == (tipo == TipoVinculoComun.Geografico);
}
