using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RegulacionYLimites;

/// <summary>Tipo institucional reconocido para cajas comunales o de ahorro (<c>reg_institucion.tipo_entidad</c>).</summary>
public enum TipoEntidadInstitucion
{
    /// <summary>Caja comunal con vínculo territorial geográfico (SEPS-2025-0148 Art. 4).</summary>
    Comunal,

    /// <summary>Caja de ahorro con vínculo no geográfico permitido (SEPS-2025-0148 Art. 5).</summary>
    Ahorro,
}

/// <summary>Estado jurídico permitido en <c>reg_institucion.estado_juridico</c>.</summary>
public enum EstadoJuridicoInstitucion
{
    /// <summary>Entidad en operación ordinaria vigente.</summary>
    Activa,

    /// <summary>Entidad en proceso de liquidación.</summary>
    EnLiquidacion,

    /// <summary>Entidad liquidada definitivamente.</summary>
    Liquidada,
}

/// <summary>Estado de adecuación normativa permitido en <c>reg_institucion.estado_regularizacion</c>.</summary>
public enum EstadoRegularizacionInstitucion
{
    /// <summary>Constitución extraordinaria ante la SEPS.</summary>
    ConstitucionExtraordinaria,

    /// <summary>En etapa de adecuación normativa.</summary>
    Adecuacion,

    /// <summary>Regularizada íntegramente ante el órgano de control.</summary>
    Regularizada,
}

/// <summary>Política institucional ante salida de socio garante (<c>reg_institucion.regla_socio_garante</c>).</summary>
public enum ReglaSocioGarante
{
    /// <summary>Impide la baja mientras subsistan garantías vigentes.</summary>
    RechazarBaja,

    /// <summary>Permite retener ahorro en respaldo de obligaciones garantizadas.</summary>
    RetenerAhorro,
}

/// <summary>
/// Raíz institucional única de la caja configurada en la instalación (<c>reg_institucion</c>;
/// SCRUM-34 / CU-D13.3, UR-09, SEPS-2025-0148 Arts. 4 y 5).
/// </summary>
public sealed class Institucion
{
    private static readonly int[] CoeficientesNatural = [2, 1, 2, 1, 2, 1, 2, 1, 2];
    private static readonly int[] CoeficientesPrivada = [4, 3, 2, 7, 6, 5, 4, 3, 2];
    private static readonly int[] CoeficientesPublica = [3, 2, 7, 6, 5, 4, 3, 2];

    private Institucion(
        Guid institucionId,
        string ruc,
        string denominacion,
        TipoEntidadInstitucion tipoEntidad,
        string resolucionSeps,
        DateOnly fechaResolucion,
        string? codigoCatastro,
        string? codigoUafe,
        DateOnly? fechaUltimaActualizacionUafe,
        EstadoJuridicoInstitucion estadoJuridico,
        EstadoRegularizacionInstitucion estadoRegularizacion,
        DateOnly fechaLimiteRegularizacion,
        bool seguroDepositos,
        string telefono,
        string correoElectronico,
        ReglaSocioGarante reglaSocioGarante,
        bool exigeAprobacionAsiento,
        bool exigeTestigoArqueo)
    {
        InstitucionId = institucionId;
        Ruc = ruc;
        Denominacion = denominacion;
        TipoEntidad = tipoEntidad;
        ResolucionSeps = resolucionSeps;
        FechaResolucion = fechaResolucion;
        CodigoCatastro = codigoCatastro;
        CodigoUafe = codigoUafe;
        FechaUltimaActualizacionUafe = fechaUltimaActualizacionUafe;
        EstadoJuridico = estadoJuridico;
        EstadoRegularizacion = estadoRegularizacion;
        FechaLimiteRegularizacion = fechaLimiteRegularizacion;
        SeguroDepositos = seguroDepositos;
        Telefono = telefono;
        CorreoElectronico = correoElectronico;
        ReglaSocioGarante = reglaSocioGarante;
        ExigeAprobacionAsiento = exigeAprobacionAsiento;
        ExigeTestigoArqueo = exigeTestigoArqueo;
    }

    /// <summary>Identificador único institucional (<c>reg_institucion.institucion_id</c>).</summary>
    public Guid InstitucionId { get; }

    /// <summary>Registro Único de Contribuyentes ecuatoriano validado de 13 dígitos.</summary>
    public string Ruc { get; }

    /// <summary>Denominación legal reconocida por la SEPS.</summary>
    public string Denominacion { get; }

    /// <summary>Clasificación institucional (comunal o de ahorro).</summary>
    public TipoEntidadInstitucion TipoEntidad { get; }

    /// <summary>Número o código de resolución SEPS que reconoce la caja.</summary>
    public string ResolucionSeps { get; }

    /// <summary>Fecha de emisión de la resolución SEPS.</summary>
    public DateOnly FechaResolucion { get; }

    /// <summary>Código de catastro SEPS cuando aplica.</summary>
    public string? CodigoCatastro { get; }

    /// <summary>Código UAFE asignado para reportes regulatorios.</summary>
    public string? CodigoUafe { get; }

    /// <summary>Última fecha de actualización ante la UAFE.</summary>
    public DateOnly? FechaUltimaActualizacionUafe { get; }

    /// <summary>Estado jurídico vigente de la caja.</summary>
    public EstadoJuridicoInstitucion EstadoJuridico { get; }

    /// <summary>Estado de regularización regulatoria.</summary>
    public EstadoRegularizacionInstitucion EstadoRegularizacion { get; }

    /// <summary>Plazo límite de regularización registrado.</summary>
    public DateOnly FechaLimiteRegularizacion { get; }

    /// <summary>Indicador normativo de seguro de depósitos (siempre falso para cajas de ahorro/comunales).</summary>
    public bool SeguroDepositos { get; }

    /// <summary>Teléfono institucional de contacto.</summary>
    public string Telefono { get; }

    /// <summary>Correo electrónico institucional válido.</summary>
    public string CorreoElectronico { get; }

    /// <summary>Regla institucional de tratamiento de socios garantes.</summary>
    public ReglaSocioGarante ReglaSocioGarante { get; }

    /// <summary>Indica si los asientos manuales exigen aprobación de segunda persona (R-05).</summary>
    public bool ExigeAprobacionAsiento { get; }

    /// <summary>Indica si el arqueo de cierre exige testigo de segunda persona (R-05).</summary>
    public bool ExigeTestigoArqueo { get; }

    /// <summary>Verifica si un tipo de vínculo común corresponde al tipo de entidad de la caja.</summary>
    public bool EsVinculoCompatible(TipoVinculoComun tipo) =>
        TipoEntidad == TipoEntidadInstitucion.Comunal
            ? tipo == TipoVinculoComun.Geografico
            : tipo != TipoVinculoComun.Geografico;

    /// <summary>Crea la entidad institucional validando RUC SRI, resolución SEPS y reglas regulatorias (CA-1, CA-5).</summary>
    public static Resultado<Institucion> Crear(
        Guid institucionId,
        string ruc,
        string denominacion,
        TipoEntidadInstitucion tipoEntidad,
        string resolucionSeps,
        DateOnly fechaResolucion,
        string? codigoCatastro,
        string? codigoUafe,
        DateOnly? fechaUltimaActualizacionUafe,
        EstadoJuridicoInstitucion estadoJuridico,
        EstadoRegularizacionInstitucion estadoRegularizacion,
        DateOnly fechaLimiteRegularizacion,
        bool seguroDepositos,
        string telefono,
        string correoElectronico,
        ReglaSocioGarante reglaSocioGarante,
        bool exigeAprobacionAsiento = true,
        bool exigeTestigoArqueo = true)
    {
        if (institucionId == Guid.Empty)
        {
            return Error.Funcional("E-REG-INSTITUCION-ID", "El identificador de la institución es obligatorio.");
        }

        var rucLimpio = ruc?.Trim() ?? string.Empty;
        if (!EsRucEcuatorianoValido(rucLimpio))
        {
            return Error.Funcional(
                "E-REG-RUC-INVALIDO",
                "El RUC de la institución no es válido o no supera la verificación del dígito comprobador.");
        }

        var denominacionLimpia = denominacion?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(denominacionLimpia) || denominacionLimpia.Length > 200)
        {
            return Error.Funcional(
                "E-REG-DENOMINACION",
                "La denominación institucional es obligatoria y no debe superar los 200 caracteres.");
        }

        var resolucionLimpia = resolucionSeps?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(resolucionLimpia) || resolucionLimpia.Length > 200)
        {
            return Error.Funcional(
                "E-REG-RESOLUCION-SEPS",
                "La resolución de reconocimiento de la SEPS es obligatoria y no debe superar los 200 caracteres.");
        }

        if (fechaResolucion == default || fechaLimiteRegularizacion == default)
        {
            return Error.Funcional(
                "E-REG-FECHAS-INSTITUCION",
                "Las fechas de resolución SEPS y límite de regularización son obligatorias.");
        }

        var catastroLimpio = NormalizarOpcional(codigoCatastro);
        if (catastroLimpio is { Length: > 200 })
        {
            return Error.Funcional("E-REG-CODIGO-CATASTRO", "El código de catastro no debe superar los 200 caracteres.");
        }

        var uafeLimpio = NormalizarOpcional(codigoUafe);
        if (uafeLimpio is { Length: > 20 })
        {
            return Error.Funcional("E-REG-CODIGO-UAFE", "El código UAFE no debe superar los 20 caracteres.");
        }

        if (seguroDepositos)
        {
            return Error.Funcional(
                "E-REG-SEGURO-DEPOSITOS",
                "Las cajas comunales y de ahorro no cuentan con seguro de depósitos COSEDE.");
        }

        var telefonoLimpio = telefono?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(telefonoLimpio) || telefonoLimpio.Length > 20)
        {
            return Error.Funcional(
                "E-REG-TELEFONO",
                "El teléfono institucional es obligatorio y no debe superar los 20 caracteres.");
        }

        var correoLimpio = correoElectronico?.Trim() ?? string.Empty;
        if (!EsCorreoValido(correoLimpio))
        {
            return Error.Funcional(
                "E-REG-CORREO",
                "El correo electrónico institucional es obligatorio y debe tener un formato válido.");
        }

        return new Institucion(
            institucionId,
            rucLimpio,
            denominacionLimpia,
            tipoEntidad,
            resolucionLimpia,
            fechaResolucion,
            catastroLimpio,
            uafeLimpio,
            fechaUltimaActualizacionUafe,
            estadoJuridico,
            estadoRegularizacion,
            fechaLimiteRegularizacion,
            seguroDepositos: false,
            telefonoLimpio,
            correoLimpio,
            reglaSocioGarante,
            exigeAprobacionAsiento,
            exigeTestigoArqueo);
    }

    /// <summary>Reconstruye la institución desde almacenamiento confiable.</summary>
    public static Institucion Reconstruir(
        Guid institucionId,
        string ruc,
        string denominacion,
        TipoEntidadInstitucion tipoEntidad,
        string resolucionSeps,
        DateOnly fechaResolucion,
        string? codigoCatastro,
        string? codigoUafe,
        DateOnly? fechaUltimaActualizacionUafe,
        EstadoJuridicoInstitucion estadoJuridico,
        EstadoRegularizacionInstitucion estadoRegularizacion,
        DateOnly fechaLimiteRegularizacion,
        bool seguroDepositos,
        string telefono,
        string correoElectronico,
        ReglaSocioGarante reglaSocioGarante,
        bool exigeAprobacionAsiento,
        bool exigeTestigoArqueo) =>
        new(
            institucionId,
            ruc,
            denominacion,
            tipoEntidad,
            resolucionSeps,
            fechaResolucion,
            codigoCatastro,
            codigoUafe,
            fechaUltimaActualizacionUafe,
            estadoJuridico,
            estadoRegularizacion,
            fechaLimiteRegularizacion,
            seguroDepositos,
            telefono,
            correoElectronico,
            reglaSocioGarante,
            exigeAprobacionAsiento,
            exigeTestigoArqueo);

    /// <summary>Valida el algoritmo oficial SRI del RUC ecuatoriano de 13 dígitos (natural, privada o pública).</summary>
    public static bool EsRucEcuatorianoValido(string? ruc)
    {
        if (string.IsNullOrWhiteSpace(ruc))
        {
            return false;
        }

        var texto = ruc.Trim();
        if (texto.Length != 13 || !texto.All(char.IsAsciiDigit))
        {
            return false;
        }

        var provincia = (texto[0] - '0') * 10 + (texto[1] - '0');
        if ((provincia < 1 || provincia > 24) && provincia != 30)
        {
            return false;
        }

        var tercerDigito = texto[2] - '0';
        return tercerDigito switch
        {
            <= 5 => EstablecimientoValido(texto, inicio: 10) && ValidarModulo10(texto),
            9 => EstablecimientoValido(texto, inicio: 10) && ValidarModulo11(texto, CoeficientesPrivada, indiceVerificador: 9),
            6 => EstablecimientoValido(texto, inicio: 9) && ValidarModulo11(texto, CoeficientesPublica, indiceVerificador: 8),
            _ => false,
        };
    }

    /// <summary>Convierte texto canónico hacia <see cref="TipoEntidadInstitucion"/>.</summary>
    public static Resultado<TipoEntidadInstitucion> ParsearTipoEntidad(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "COMUNAL" => TipoEntidadInstitucion.Comunal,
            "AHORRO" => TipoEntidadInstitucion.Ahorro,
            _ => Error.Funcional("E-REG-TIPO-ENTIDAD", "El tipo de entidad institucional debe ser COMUNAL o AHORRO."),
        };

    /// <summary>Convierte texto canónico hacia <see cref="EstadoJuridicoInstitucion"/>.</summary>
    public static Resultado<EstadoJuridicoInstitucion> ParsearEstadoJuridico(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ACTIVA" => EstadoJuridicoInstitucion.Activa,
            "EN_LIQUIDACION" => EstadoJuridicoInstitucion.EnLiquidacion,
            "LIQUIDADA" => EstadoJuridicoInstitucion.Liquidada,
            _ => Error.Funcional("E-REG-ESTADO-JURIDICO", "El estado jurídico indicado no es válido."),
        };

    /// <summary>Convierte texto canónico hacia <see cref="EstadoRegularizacionInstitucion"/>.</summary>
    public static Resultado<EstadoRegularizacionInstitucion> ParsearEstadoRegularizacion(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "CONSTITUCION_EXTRAORDINARIA" => EstadoRegularizacionInstitucion.ConstitucionExtraordinaria,
            "ADECUACION" => EstadoRegularizacionInstitucion.Adecuacion,
            "REGULARIZADA" => EstadoRegularizacionInstitucion.Regularizada,
            _ => Error.Funcional("E-REG-ESTADO-REGULARIZACION", "El estado de regularización indicado no es válido."),
        };

    /// <summary>Convierte texto canónico hacia <see cref="ReglaSocioGarante"/>.</summary>
    public static Resultado<ReglaSocioGarante> ParsearReglaSocioGarante(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "RECHAZAR_BAJA" => ReglaSocioGarante.RechazarBaja,
            "RETENER_AHORRO" => ReglaSocioGarante.RetenerAhorro,
            _ => Error.Funcional("E-REG-REGLA-GARANTE", "La regla de socio garante indicada no es válida."),
        };

    /// <summary>Devuelve el literal SQLite de <see cref="TipoEntidad"/>.</summary>
    public string TipoEntidadComoTexto() => TipoEntidad switch
    {
        TipoEntidadInstitucion.Comunal => "COMUNAL",
        TipoEntidadInstitucion.Ahorro => "AHORRO",
        _ => throw new InvalidOperationException("Tipo de entidad no soportado."),
    };

    /// <summary>Devuelve el literal SQLite de <see cref="EstadoJuridico"/>.</summary>
    public string EstadoJuridicoComoTexto() => EstadoJuridico switch
    {
        EstadoJuridicoInstitucion.Activa => "ACTIVA",
        EstadoJuridicoInstitucion.EnLiquidacion => "EN_LIQUIDACION",
        EstadoJuridicoInstitucion.Liquidada => "LIQUIDADA",
        _ => throw new InvalidOperationException("Estado jurídico no soportado."),
    };

    /// <summary>Devuelve el literal SQLite de <see cref="EstadoRegularizacion"/>.</summary>
    public string EstadoRegularizacionComoTexto() => EstadoRegularizacion switch
    {
        EstadoRegularizacionInstitucion.ConstitucionExtraordinaria => "CONSTITUCION_EXTRAORDINARIA",
        EstadoRegularizacionInstitucion.Adecuacion => "ADECUACION",
        EstadoRegularizacionInstitucion.Regularizada => "REGULARIZADA",
        _ => throw new InvalidOperationException("Estado de regularización no soportado."),
    };

    /// <summary>Devuelve el literal SQLite de <see cref="ReglaSocioGarante"/>.</summary>
    public string ReglaSocioGaranteComoTexto() => ReglaSocioGarante switch
    {
        ReglaSocioGarante.RechazarBaja => "RECHAZAR_BAJA",
        ReglaSocioGarante.RetenerAhorro => "RETENER_AHORRO",
        _ => throw new InvalidOperationException("Regla de socio garante no soportada."),
    };

    private static string? NormalizarOpcional(string? valor)
    {
        var limpio = valor?.Trim();
        return string.IsNullOrEmpty(limpio) ? null : limpio;
    }

    private static bool EsCorreoValido(string correo)
    {
        if (string.IsNullOrEmpty(correo) || correo.Length > 254 || correo.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var arroba = correo.IndexOf('@');
        if (arroba <= 0 || arroba != correo.LastIndexOf('@') || arroba >= correo.Length - 1)
        {
            return false;
        }

        var dominio = correo[(arroba + 1)..];
        var punto = dominio.IndexOf('.');
        return punto > 0 && punto < dominio.Length - 1;
    }

    private static bool EstablecimientoValido(string ruc, int inicio)
    {
        var numero = 0;
        for (var i = inicio; i < 13; i++)
        {
            numero = numero * 10 + (ruc[i] - '0');
        }

        return numero >= 1;
    }

    private static bool ValidarModulo10(string ruc)
    {
        var suma = 0;
        for (var i = 0; i < 9; i++)
        {
            var producto = (ruc[i] - '0') * CoeficientesNatural[i];
            if (producto >= 10)
            {
                producto -= 9;
            }

            suma += producto;
        }

        var residuo = suma % 10;
        var esperado = residuo == 0 ? 0 : 10 - residuo;
        return esperado == (ruc[9] - '0');
    }

    private static bool ValidarModulo11(string ruc, int[] coeficientes, int indiceVerificador)
    {
        var suma = 0;
        for (var i = 0; i < coeficientes.Length; i++)
        {
            suma += (ruc[i] - '0') * coeficientes[i];
        }

        var residuo = suma % 11;
        var esperado = residuo == 0 ? 0 : 11 - residuo;
        if (esperado == 10)
        {
            return false;
        }

        return esperado == (ruc[indiceVerificador] - '0');
    }
}
