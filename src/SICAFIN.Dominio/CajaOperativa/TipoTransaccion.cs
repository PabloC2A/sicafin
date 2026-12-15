using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.CajaOperativa;

/// <summary>Módulo funcional al que pertenece un tipo de transacción (<c>tes_tipo_transaccion.modulo</c>).</summary>
public enum ModuloTransaccion
{
    Aho,
    Cre,
    Per,
    Tes,
    Con,
}

/// <summary>Naturaleza de flujo de efectivo o contable del tipo de transacción (<c>'I'</c> o <c>'E'</c>).</summary>
public enum NaturalezaTransaccion
{
    Ingreso,
    Egreso,
}

/// <summary>
/// Definición configurable de un tipo de transacción financiera y su regla de doble firma
/// (<c>tes_tipo_transaccion</c>; <c>R-03</c>). El código y la
/// elegibilidad normativa pertenecen al catálogo cerrado (<c>Art. 316</c>) y no se modifican.
/// </summary>
public sealed class TipoTransaccion
{
    public const string CompensacionCargos = "COMPENSACION_CARGOS";

    /// <summary>Código de error de una categoría ausente o no permitida en el catálogo normativo.</summary>
    public const string CodigoNoPermitido = "E-TES-TIPO-NO-PERMITIDO";

    /// <summary>Límite físico superior admitido por <c>tes_tipo_transaccion.monto_doble_firma</c> en centavos.</summary>
    public const long MontoMaximoCentavos = Dinero.MaximoCentavos;

    private TipoTransaccion(
        Guid tipoId,
        string codigo,
        ModuloTransaccion modulo,
        NaturalezaTransaccion naturaleza,
        bool afectaEfectivo,
        bool permitidaNorma,
        bool requiereDobleFirma,
        Dinero montoDobleFirma)
    {
        TipoId = tipoId;
        Codigo = codigo;
        Modulo = modulo;
        Naturaleza = naturaleza;
        AfectaEfectivo = afectaEfectivo;
        PermitidaNorma = permitidaNorma;
        RequiereDobleFirma = requiereDobleFirma;
        MontoDobleFirma = montoDobleFirma;
    }

    /// <summary>Identificador único del tipo de transacción (<c>tes_tipo_transaccion.tipo_id</c>).</summary>
    public Guid TipoId { get; }

    /// <summary>Código único normalizado del tipo de transacción.</summary>
    public string Codigo { get; }

    /// <summary>Módulo funcional asociado al tipo de transacción.</summary>
    public ModuloTransaccion Modulo { get; private set; }

    /// <summary>Naturaleza operativa (<see cref="NaturalezaTransaccion.Ingreso"/> o <see cref="NaturalezaTransaccion.Egreso"/>).</summary>
    public NaturalezaTransaccion Naturaleza { get; private set; }

    /// <summary>Indica si la operación mueve efectivo en ventanilla o fondo.</summary>
    public bool AfectaEfectivo { get; private set; }

    /// <summary>Indica si el tipo de transacción está habilitado por la normativa vigente.</summary>
    public bool PermitidaNorma { get; }

    /// <summary>Indica si la operación requiere doble firma de supervisor.</summary>
    public bool RequiereDobleFirma { get; private set; }

    /// <summary>Umbral mínimo desde el cual aplica doble firma (<c>0</c> exige doble firma para todo monto cuando está activa).</summary>
    public Dinero MontoDobleFirma { get; private set; }

    /// <summary>
    /// Reconstruye un tipo de transacción desde la base de datos, incluyendo filas históricas o
    /// semilla con <c>permitida_norma = 0</c> (por ejemplo <c>MULTA</c> o <c>PAGO_NOMINA</c>).
    /// </summary>
    public static TipoTransaccion Reconstruir(
        Guid tipoId,
        string codigo,
        ModuloTransaccion modulo,
        NaturalezaTransaccion naturaleza,
        bool afectaEfectivo,
        bool permitidaNorma,
        bool requiereDobleFirma,
        Dinero montoDobleFirma) =>
        new(
            tipoId,
            codigo,
            modulo,
            naturaleza,
            afectaEfectivo,
            permitidaNorma,
            requiereDobleFirma,
            montoDobleFirma);

    /// <summary>
    /// Actualiza los atributos operativos de un tipo permitido del catálogo aplicando <c>R-03</c>,
    /// sin mutar el estado si alguna validación falla. <paramref name="codigo"/> identifica la
    /// categoría y debe coincidir con el registrado; <see cref="PermitidaNorma"/> no es modificable.
    /// </summary>
    public Resultado Actualizar(
        string codigo,
        ModuloTransaccion modulo,
        NaturalezaTransaccion naturaleza,
        bool afectaEfectivo,
        bool requiereDobleFirma,
        Dinero montoDobleFirma)
    {
        if (!PermitidaNorma)
        {
            return Error.Funcional(
                CodigoNoPermitido,
                "Solo los tipos de transacción permitidos por la normativa vigente pueden configurarse.");
        }

        if (!string.Equals(codigo?.Trim(), Codigo, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-TES-TIPO-CODIGO-INMUTABLE",
                "El código identifica la categoría del catálogo y no puede cambiarse.");
        }

        if (Codigo == CompensacionCargos && (modulo != ModuloTransaccion.Aho || naturaleza != NaturalezaTransaccion.Egreso || afectaEfectivo))
        {
            return Error.Funcional("E-TES-COMPENSACION", "La compensación de cargos es un débito de ahorro sin efectivo.");
        }

        var validacion = ValidarConfiguracion(modulo, naturaleza, requiereDobleFirma, montoDobleFirma);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        Modulo = modulo;
        Naturaleza = naturaleza;
        AfectaEfectivo = afectaEfectivo;
        RequiereDobleFirma = requiereDobleFirma;
        MontoDobleFirma = montoDobleFirma;
        return Resultado.Exito();
    }

    /// <summary>
    /// Determina si una transacción por <paramref name="monto"/> exige doble firma según la regla
    /// <c>R-03</c>.
    /// </summary>
    public bool RequiereDobleFirmaPara(Dinero monto) =>
        RequiereDobleFirma && monto.Centavos >= MontoDobleFirma.Centavos;

    /// <summary>Convierte el literal SQLite (<c>AHO</c>, <c>CRE</c>, <c>PER</c>, <c>TES</c>, <c>CON</c>) hacia <see cref="ModuloTransaccion"/>.</summary>
    public static Resultado<ModuloTransaccion> ParsearModulo(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "AHO" => ModuloTransaccion.Aho,
            "CRE" => ModuloTransaccion.Cre,
            "PER" => ModuloTransaccion.Per,
            "TES" => ModuloTransaccion.Tes,
            "CON" => ModuloTransaccion.Con,
            _ => Error.Funcional(
                "E-TES-TIPO-MODULO-INVALIDO",
                "El módulo del tipo de transacción debe ser AHO, CRE, PER, TES o CON."),
        };

    /// <summary>Devuelve el literal canónico SQLite de <paramref name="modulo"/>.</summary>
    public static string FormatearModulo(ModuloTransaccion modulo) => modulo switch
    {
        ModuloTransaccion.Aho => "AHO",
        ModuloTransaccion.Cre => "CRE",
        ModuloTransaccion.Per => "PER",
        ModuloTransaccion.Tes => "TES",
        ModuloTransaccion.Con => "CON",
        _ => throw new ArgumentOutOfRangeException(nameof(modulo), modulo, "Módulo de transacción no soportado."),
    };

    /// <summary>Convierte el literal SQLite (<c>I</c> o <c>E</c>) hacia <see cref="NaturalezaTransaccion"/>.</summary>
    public static Resultado<NaturalezaTransaccion> ParsearNaturaleza(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "I" or "INGRESO" => NaturalezaTransaccion.Ingreso,
            "E" or "EGRESO" => NaturalezaTransaccion.Egreso,
            _ => Error.Funcional(
                "E-TES-TIPO-NATURALEZA-INVALIDA",
                "La naturaleza del tipo de transacción debe ser I (Ingreso) o E (Egreso)."),
        };

    /// <summary>Devuelve el literal canónico SQLite (<c>I</c> o <c>E</c>) de <paramref name="naturaleza"/>.</summary>
    public static string FormatearNaturaleza(NaturalezaTransaccion naturaleza) => naturaleza switch
    {
        NaturalezaTransaccion.Ingreso => "I",
        NaturalezaTransaccion.Egreso => "E",
        _ => throw new ArgumentOutOfRangeException(nameof(naturaleza), naturaleza, "Naturaleza de transacción no soportada."),
    };

    /// <summary>Devuelve el literal canónico SQLite de <see cref="Modulo"/>.</summary>
    public string ModuloComoTexto() => FormatearModulo(Modulo);

    /// <summary>Devuelve el literal canónico SQLite de <see cref="Naturaleza"/>.</summary>
    public string NaturalezaComoTexto() => FormatearNaturaleza(Naturaleza);

    private static Resultado ValidarConfiguracion(
        ModuloTransaccion modulo,
        NaturalezaTransaccion naturaleza,
        bool requiereDobleFirma,
        Dinero montoDobleFirma)
    {
        if (!Enum.IsDefined(modulo))
        {
            return Error.Funcional(
                "E-TES-TIPO-MODULO-INVALIDO",
                "El módulo del tipo de transacción debe ser AHO, CRE, PER, TES o CON.");
        }

        if (!Enum.IsDefined(naturaleza))
        {
            return Error.Funcional(
                "E-TES-TIPO-NATURALEZA-INVALIDA",
                "La naturaleza del tipo de transacción debe ser I (Ingreso) o E (Egreso).");
        }

        if (montoDobleFirma.Centavos < 0 || montoDobleFirma.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-TES-DOBLE-FIRMA-MONTO-INVALIDO",
                "El monto de doble firma no puede ser negativo ni superar el máximo permitido.");
        }

        if (!requiereDobleFirma && montoDobleFirma.Centavos > 0)
        {
            return Error.Funcional(
                "E-TES-DOBLE-FIRMA-INCONSISTENTE",
                "No se puede configurar un monto de doble firma mayor a cero cuando la doble firma está desactivada.");
        }

        return Resultado.Exito();
    }
}
