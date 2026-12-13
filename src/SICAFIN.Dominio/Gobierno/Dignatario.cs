using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.GestionDocumental;

using SICAFIN.Dominio.Institucion;


namespace SICAFIN.Dominio.Gobierno;

/// <summary>Datos de una verificación de requisito, pendientes de persistencia.</summary>
public sealed record VerificacionRequisito(
    Guid DignatarioId,
    Guid RequisitoId,
    DateOnly Fecha,
    bool Cumple,
    Guid ArchivoId,
    Guid ResponsableId,
    string? Observacion);

/// <summary>Dignatario y correspondencia de requisitos de su cargo (<c>gob_dignatario</c>; extendido por).</summary>
public sealed class Dignatario
{
    /// <summary>Límite físico superior en centavos permitido para <c>gob_dignatario.caucion</c>.</summary>
    public const long MaximoCaucionCentavos = Dinero.MaximoCentavos;

    private Dignatario(
        Guid dignatarioId,
        Guid socioId,
        string cargo,
        string calidad,
        Organo organo,
        DateOnly posesion,
        DateOnly? cese,
        string? motivoCese,
        Dinero? caucion)
    {
        DignatarioId = dignatarioId;
        SocioId = socioId;
        Cargo = cargo;
        Calidad = calidad;
        Organo = organo;
        Posesion = posesion;
        Cese = cese;
        MotivoCese = motivoCese;
        Caucion = caucion;
    }

    /// <summary>Identificador único del dignatario (<c>gob_dignatario.dignatario_id</c>).</summary>
    public Guid DignatarioId { get; }

    /// <summary>Identificador del socio posesionado (<c>gob_dignatario.socio_id</c>).</summary>
    public Guid SocioId { get; }

    /// <summary>Cargo institucional ejercido (<c>gob_dignatario.cargo</c>).</summary>
    public string Cargo { get; }

    /// <summary>Calidad de ejercicio: <c>PRINCIPAL</c> o <c>SUPLENTE</c>.</summary>
    public string Calidad { get; }

    /// <summary>Órgano institucional al que pertenece el dignatario.</summary>
    public Organo Organo { get; }

    /// <summary>Fecha de posesión en el cargo (<c>gob_dignatario.posesion</c>).</summary>
    public DateOnly Posesion { get; }

    /// <summary>Fecha de cese de funciones cuando ya dejó el cargo.</summary>
    public DateOnly? Cese { get; private set; }

    /// <summary>Motivo normativo de cese (<c>FIN_PERIODO</c>, <c>RENUNCIA</c>, <c>REMOCION</c>, <c>FALLECIMIENTO</c>).</summary>
    public string? MotivoCese { get; private set; }

    /// <summary>Valor de caución registrado cuando aplica al cargo.</summary>
    public Dinero? Caucion { get; private set; }

    /// <summary>Indica si el dignatario continúa en funciones (<c>cese IS NULL</c>).</summary>
    public bool EnFunciones => Cese is null;

    /// <summary>Construye la identidad y el cargo necesarios para verificar requisitos.</summary>
    public static Resultado<Dignatario> Crear(Guid dignatarioId, string cargo, Organo organo)
    {
        var cargoNormalizado = NormalizarCargo(cargo);
        if (dignatarioId == Guid.Empty || organo is null || cargoNormalizado is null)
        {
            return Error.Funcional("E-GOB-DIGNATARIO", "Los datos del dignatario no son válidos.");
        }

        return new Dignatario(
            dignatarioId,
            Guid.Empty,
            cargoNormalizado,
            "PRINCIPAL",
            organo,
            default,
            cese: null,
            motivoCese: null,
            caucion: null);
    }

    /// <summary>Crea una nueva posesión completa de dignatario validando cargo, calidad, órgano y caución opcional.</summary>
    public static Resultado<Dignatario> Crear(
        Guid dignatarioId,
        Organo organo,
        Guid socioId,
        string? cargo,
        string? calidad,
        DateOnly fechaPosesion,
        Dinero? caucion = null)
    {
        if (dignatarioId == Guid.Empty || socioId == Guid.Empty || organo is null || fechaPosesion == default)
        {
            return Error.Funcional("E-GOB-DIGNATARIO", "Los datos obligatorios de posesión del dignatario están incompletos.");
        }

        var cargoNormalizado = NormalizarCargo(cargo);
        if (cargoNormalizado is null)
        {
            return Error.Funcional("E-GOB-CARGO-INVALIDO", "El cargo del dignatario no corresponde al catálogo permitido.");
        }

        if (cargoNormalizado == "REPRESENTANTE_ASAMBLEA" && organo.Tipo != TipoOrgano.Gobierno)
        {
            return Error.Funcional(
                "E-GOB-CARGO-ORGANO",
                "El cargo REPRESENTANTE_ASAMBLEA solo puede posesionarse en el órgano de gobierno.");
        }

        var calidadNormalizada = NormalizarCalidad(calidad);
        if (calidadNormalizada is null)
        {
            return Error.Funcional("E-GOB-CALIDAD-INVALIDA", "La calidad del dignatario debe ser PRINCIPAL o SUPLENTE.");
        }

        var dignatario = new Dignatario(
            dignatarioId,
            socioId,
            cargoNormalizado,
            calidadNormalizada,
            organo,
            fechaPosesion,
            cese: null,
            motivoCese: null,
            caucion: null);

        if (caucion is { } valorCaucion)
        {
            var registroCaucion = dignatario.RegistrarCaucion(valorCaucion);
            if (registroCaucion.EsFallo)
            {
                return registroCaucion.Error;
            }
        }

        return dignatario;
    }

    /// <summary>Reconstruye un dignatario persistido desde <c>gob_dignatario</c>.</summary>
    public static Dignatario Reconstruir(
        Guid dignatarioId,
        Organo organo,
        Guid socioId,
        string cargo,
        string calidad,
        DateOnly posesion,
        DateOnly? cese,
        string? motivoCese,
        Dinero? caucion)
    {
        ArgumentNullException.ThrowIfNull(organo);
        return new(dignatarioId, socioId, cargo, calidad, organo, posesion, cese, motivoCese, caucion);
    }

    /// <summary>Normaliza y valida el texto de un cargo permitido por <c>gob_dignatario.cargo</c>.</summary>
    public static string? NormalizarCargo(string? cargo)
    {
        var limpio = cargo?.Trim().ToUpperInvariant();
        return limpio is not null && EsCargoPermitido(limpio) ? limpio : null;
    }

    /// <summary>Normaliza y valida el texto de la calidad (<c>PRINCIPAL</c> o <c>SUPLENTE</c>).</summary>
    public static string? NormalizarCalidad(string? calidad) =>
        (calidad?.Trim().ToUpperInvariant()) switch
        {
            "PRINCIPAL" => "PRINCIPAL",
            "SUPLENTE" => "SUPLENTE",
            _ => null,
        };

    /// <summary>Normaliza y valida el motivo de cese permitido por <c>gob_dignatario.motivo_cese</c>.</summary>
    public static string? NormalizarMotivoCese(string? motivoCese) =>
        (motivoCese?.Trim().ToUpperInvariant()) switch
        {
            "FIN_PERIODO" => "FIN_PERIODO",
            "RENUNCIA" => "RENUNCIA",
            "REMOCION" => "REMOCION",
            "FALLECIMIENTO" => "FALLECIMIENTO",
            _ => null,
        };

    private static bool EsCargoPermitido(string? cargo) =>
        cargo is "PRESIDENTE" or "VICEPRESIDENTE" or "SECRETARIO" or "VOCAL"
            or "REPRESENTANTE_ASAMBLEA" or "REPRESENTANTE_LEGAL" or "OFICIAL_CUMPLIMIENTO";

    /// <summary>Registra o actualiza el valor de caución del dignatario en funciones.</summary>
    public Resultado RegistrarCaucion(Dinero valor)
    {
        if (!EnFunciones)
        {
            return Error.Funcional(
                "E-GOB-DIGNATARIO-CESADO",
                "El dignatario ya cesó en sus funciones y no admite registro de caución.");
        }

        if (valor.Centavos < 0 || valor.Centavos > MaximoCaucionCentavos)
        {
            return Error.Funcional(
                "E-GOB-CAUCION-INVALIDA",
                "El valor de la caución debe ser mayor o igual a cero y estar dentro del límite permitido.");
        }

        Caucion = valor;
        return Resultado.Exito();
    }

    /// <summary>Registra el cese de funciones del dignatario validando fecha y motivo normativo.</summary>
    internal Resultado Cesar(DateOnly fechaCese, string? motivoCese)
    {
        if (!EnFunciones)
        {
            return Error.Funcional("E-GOB-DIGNATARIO-CESADO", "El dignatario ya cesó en sus funciones.");
        }

        if (fechaCese == default || fechaCese < Posesion)
        {
            return Error.Funcional(
                "E-GOB-CESE-INVALIDO",
                "La fecha de cese es obligatoria y no puede ser anterior a la fecha de posesión.");
        }

        var motivoNormalizado = NormalizarMotivoCese(motivoCese);
        if (motivoNormalizado is null)
        {
            return Error.Funcional(
                "E-GOB-MOTIVO-CESE",
                "El motivo de cese debe ser FIN_PERIODO, RENUNCIA, REMOCION o FALLECIMIENTO.");
        }

        Cese = fechaCese;
        MotivoCese = motivoNormalizado;
        return Resultado.Exito();
    }

    /// <summary>
    /// Devuelve la categoría normativa en <c>reg_requisito_cargo.cargo</c> aplicable al dignatario,
    /// o <c>null</c> si su cargo u órgano no requiere verificación en <c>reg_requisito_cargo</c>.
    /// </summary>
    public string? CargoRequisitoAplicable()
    {
        if (Cargo == "REPRESENTANTE_LEGAL")
        {
            return "REPRESENTANTE_LEGAL";
        }

        if (Organo.Tipo is TipoOrgano.Directivo or TipoOrgano.Control
            && Cargo is "PRESIDENTE" or "VICEPRESIDENTE" or "SECRETARIO" or "VOCAL")
        {
            return "VOCAL";
        }

        return null;
    }

    /// <summary>Verifica correspondencia, vigencia y observación con respaldo y fecha explícitos.</summary>
    public Resultado<VerificacionRequisito> VerificarRequisito(
        RequisitoCargo requisito, bool cumple, ArchivoDigital respaldo, DateOnly fecha, Guid responsableId, string? observacion)
    {
        if (requisito is null || respaldo is null || respaldo.ArchivoId == Guid.Empty
            || fecha == default || responsableId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-VERIFICACION", "El requisito, respaldo y responsable son obligatorios.");
        }

        var cargoAplicable = CargoRequisitoAplicable();
        if (cargoAplicable is null
            || requisito.Cargo != cargoAplicable
            || requisito.VigenteDesde > fecha
            || (requisito.VigenteHasta is not null && requisito.VigenteHasta < fecha))
        {
            return Error.Funcional(CodigosError.Gob001, "El requisito no corresponde al cargo del dignatario o no está vigente a la fecha.");
        }

        var validacion = VerificadorRequisitosCargo.ValidarObservacion(cumple, observacion);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        if (observacion is not null && observacion.EnumerateRunes().Count() > 2000)
        {
            return Error.Funcional("E-GOB-OBSERVACION", "La observación no debe superar los 2000 caracteres.");
        }

        return new VerificacionRequisito(DignatarioId, requisito.RequisitoId, fecha, cumple, respaldo.ArchivoId, responsableId, observacion);
    }
}
