using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Inversiones;


namespace SICAFIN.Dominio.RiesgoCrediticio;

/// <summary>Tipo de activo sujeto a calificación de riesgo (<c>cre_matriz_calificacion.tipo_activo</c>).</summary>
public enum TipoActivoCalificacion
{
    Cartera = 1,
    CuentaPorCobrar = 2,
    OtroActivo = 3,
    Inversion = 4,
    BienAdjudicado = 5,
}

/// <summary>Método de calificación de una banda (<c>cre_matriz_calificacion.metodo</c>).</summary>
public enum MetodoCalificacion
{
    DiasMora = 1,
    Cualitativo = 2,
    Doceavos = 3,
}

/// <summary>
/// Banda versionada de calificación de activos de riesgo y rango normativo de provisión
/// (<c>cre_matriz_calificacion</c>; <c>CU-D12.6</c>, <c>SCRUM-96</c>, <c>N-02</c>, <c>RNF-23</c>).
/// Los porcentajes se expresan en millonésimas de porcentaje (<c>1_000_000</c> = 1 %, <c>100_000_000</c> = 100 %).
/// </summary>
public sealed class MatrizCalificacion
{
    public const long MaximoPorcentaje = 100_000_000L;

    private static readonly HashSet<string> CategoriasCartera =
    [
        "A1", "A2", "A3", "B1", "B2", "C1", "C2", "D", "E",
    ];

    private static readonly HashSet<string> CategoriasOtrosActivos =
    [
        "A", "B", "C", "D", "E",
    ];

    private MatrizCalificacion(
        Guid matrizCalificacionId,
        Guid articuloId,
        TipoActivoCalificacion tipoActivo,
        Guid? segmentoId,
        string categoria,
        MetodoCalificacion metodo,
        int? diasDesde,
        int? diasHasta,
        long pctMinimo,
        long pctMaximo,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEnUtc)
    {
        MatrizCalificacionId = matrizCalificacionId;
        ArticuloId = articuloId;
        TipoActivo = tipoActivo;
        SegmentoId = segmentoId;
        Categoria = categoria;
        Metodo = metodo;
        DiasDesde = diasDesde;
        DiasHasta = diasHasta;
        PctMinimo = pctMinimo;
        PctMaximo = pctMaximo;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        RegistradoEnUtc = registradoEnUtc;
    }

    public Guid MatrizCalificacionId { get; }
    public Guid ArticuloId { get; }
    public TipoActivoCalificacion TipoActivo { get; }
    public Guid? SegmentoId { get; }
    public string Categoria { get; }
    public MetodoCalificacion Metodo { get; }
    public int? DiasDesde { get; }
    public int? DiasHasta { get; }
    public long PctMinimo { get; }
    public long PctMaximo { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; private set; }
    public DateTimeOffset RegistradoEnUtc { get; }

    /// <summary>Crea y valida una nueva banda de calificación según las restricciones físicas y normativas.</summary>
    public static Resultado<MatrizCalificacion> Crear(
        Guid matrizCalificacionId,
        Guid articuloId,
        TipoActivoCalificacion tipoActivo,
        Guid? segmentoId,
        string categoria,
        MetodoCalificacion metodo,
        int? diasDesde,
        int? diasHasta,
        long pctMinimo,
        long pctMaximo,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEnUtc)
    {
        if (matrizCalificacionId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-MATRIZ-ID", "El identificador de la banda de calificación es obligatorio.");
        }

        if (articuloId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-MATRIZ-ARTICULO", "El artículo normativo de respaldo es obligatorio.");
        }

        if (!Enum.IsDefined(tipoActivo))
        {
            return Error.Funcional(
                "E-CRE-MATRIZ-TIPO-ACTIVO",
                "El tipo de activo debe ser CARTERA, CUENTA_POR_COBRAR, OTRO_ACTIVO, INVERSION o BIEN_ADJUDICADO.");
        }

        if (!Enum.IsDefined(metodo))
        {
            return Error.Funcional(
                "E-CRE-MATRIZ-METODO",
                "El método de calificación debe ser DIAS_MORA, CUALITATIVO o DOCEAVOS.");
        }

        var esCartera = tipoActivo == TipoActivoCalificacion.Cartera;
        var tieneSegmento = segmentoId is { } seg && seg != Guid.Empty;
        if (esCartera && !tieneSegmento)
        {
            return Error.Funcional("E-CRE-MATRIZ-SEGMENTO", "Las bandas de cartera requieren un segmento de crédito válido.");
        }

        if (!esCartera && segmentoId is not null)
        {
            return Error.Funcional("E-CRE-MATRIZ-SEGMENTO", "Solo las bandas de tipo CARTERA pueden asociarse a un segmento de crédito.");
        }

        var categoriaNorm = categoria?.Trim().ToUpperInvariant() ?? string.Empty;
        var categoriasPermitidas = esCartera ? CategoriasCartera : CategoriasOtrosActivos;
        if (!categoriasPermitidas.Contains(categoriaNorm))
        {
            return Error.Funcional(
                "E-CRE-MATRIZ-CATEGORIA",
                esCartera
                    ? "Para CARTERA la categoría debe pertenecer a la Tabla 21 (A1, A2, A3, B1, B2, C1, C2, D o E)."
                    : "Para activos distintos de cartera la categoría debe ser A, B, C, D o E.");
        }

        if (metodo == MetodoCalificacion.Cualitativo && tipoActivo != TipoActivoCalificacion.Inversion)
        {
            return Error.Funcional("E-CRE-MATRIZ-METODO", "El método CUALITATIVO solo aplica al tipo de activo INVERSION.");
        }

        if (metodo == MetodoCalificacion.Doceavos && tipoActivo != TipoActivoCalificacion.BienAdjudicado)
        {
            return Error.Funcional("E-CRE-MATRIZ-METODO", "El método DOCEAVOS solo aplica al tipo de activo BIEN_ADJUDICADO.");
        }

        if (metodo == MetodoCalificacion.DiasMora)
        {
            if (diasDesde is null || diasDesde < 0)
            {
                return Error.Funcional("E-CRE-MATRIZ-DIAS", "El método DIAS_MORA requiere días desde mayor o igual a cero.");
            }

            if (diasHasta is not null && diasHasta < diasDesde)
            {
                return Error.Funcional("E-CRE-MATRIZ-DIAS", "El límite superior de días de mora no puede ser menor al límite inferior.");
            }
        }
        else if (diasDesde is not null || diasHasta is not null)
        {
            return Error.Funcional("E-CRE-MATRIZ-DIAS", "Solo el método DIAS_MORA admite rangos de días de mora.");
        }

        if (pctMinimo < 0 || pctMaximo < 0 || pctMinimo > pctMaximo || pctMaximo > MaximoPorcentaje)
        {
            return Error.Funcional(
                "E-CRE-MATRIZ-PORCENTAJE",
                "Los porcentajes mínimo y máximo deben estar entre 0 % y 100 % y cumplir pct_minimo <= pct_maximo.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional(
                "E-CRE-MATRIZ-VIGENCIA",
                "La fecha de fin de vigencia no puede ser anterior a la fecha de inicio de vigencia.");
        }

        return new MatrizCalificacion(
            matrizCalificacionId,
            articuloId,
            tipoActivo,
            esCartera ? segmentoId : null,
            categoriaNorm,
            metodo,
            diasDesde,
            diasHasta,
            pctMinimo,
            pctMaximo,
            vigenteDesde,
            vigenteHasta,
            registradoEnUtc.ToUniversalTime());
    }

    /// <summary>Rehidrata una banda de calificación persistida desde SQLite.</summary>
    public static MatrizCalificacion Rehidratar(
        Guid matrizCalificacionId,
        Guid articuloId,
        TipoActivoCalificacion tipoActivo,
        Guid? segmentoId,
        string categoria,
        MetodoCalificacion metodo,
        int? diasDesde,
        int? diasHasta,
        long pctMinimo,
        long pctMaximo,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEnUtc) =>
        new(
            matrizCalificacionId,
            articuloId,
            tipoActivo,
            segmentoId,
            categoria,
            metodo,
            diasDesde,
            diasHasta,
            pctMinimo,
            pctMaximo,
            vigenteDesde,
            vigenteHasta,
            registradoEnUtc.ToUniversalTime());

    /// <summary>Indica si la banda está vigente en la fecha consultada.</summary>
    public bool EstaVigenteEn(DateOnly fecha) =>
        fecha >= VigenteDesde && (VigenteHasta is null || fecha <= VigenteHasta.Value);

    /// <summary>Indica si un porcentaje de provisión se encuentra dentro del rango [PctMinimo, PctMaximo].</summary>
    public bool ContienePorcentaje(long pctProvision) =>
        pctProvision >= PctMinimo && pctProvision <= PctMaximo;

    /// <summary>Cierra la vigencia de la banda sin mutar sus atributos históricos (<c>E-DAT-004</c>).</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004, "La vigencia de la banda de calificación ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional(
                "E-CRE-MATRIZ-VIGENCIA",
                "La fecha de cierre de vigencia no puede ser anterior a la fecha de inicio de vigencia.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    public string TipoActivoComoTexto() => TipoActivo switch
    {
        TipoActivoCalificacion.Cartera => "CARTERA",
        TipoActivoCalificacion.CuentaPorCobrar => "CUENTA_POR_COBRAR",
        TipoActivoCalificacion.OtroActivo => "OTRO_ACTIVO",
        TipoActivoCalificacion.Inversion => "INVERSION",
        TipoActivoCalificacion.BienAdjudicado => "BIEN_ADJUDICADO",
        _ => throw new InvalidOperationException($"Tipo de activo de calificación no reconocido: {TipoActivo}."),
    };

    public string MetodoComoTexto() => Metodo switch
    {
        MetodoCalificacion.DiasMora => "DIAS_MORA",
        MetodoCalificacion.Cualitativo => "CUALITATIVO",
        MetodoCalificacion.Doceavos => "DOCEAVOS",
        _ => throw new InvalidOperationException($"Método de calificación no reconocido: {Metodo}."),
    };

    public static Resultado<TipoActivoCalificacion> ParsearTipoActivo(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "CARTERA" => TipoActivoCalificacion.Cartera,
            "CUENTA_POR_COBRAR" => TipoActivoCalificacion.CuentaPorCobrar,
            "OTRO_ACTIVO" => TipoActivoCalificacion.OtroActivo,
            "INVERSION" => TipoActivoCalificacion.Inversion,
            "BIEN_ADJUDICADO" => TipoActivoCalificacion.BienAdjudicado,
            _ => Error.Funcional(
                "E-CRE-MATRIZ-TIPO-ACTIVO",
                "El tipo de activo debe ser CARTERA, CUENTA_POR_COBRAR, OTRO_ACTIVO, INVERSION o BIEN_ADJUDICADO."),
        };

    public static Resultado<MetodoCalificacion> ParsearMetodo(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "DIAS_MORA" => MetodoCalificacion.DiasMora,
            "CUALITATIVO" => MetodoCalificacion.Cualitativo,
            "DOCEAVOS" => MetodoCalificacion.Doceavos,
            _ => Error.Funcional(
                "E-CRE-MATRIZ-METODO",
                "El método de calificación debe ser DIAS_MORA, CUALITATIVO o DOCEAVOS."),
        };
}
