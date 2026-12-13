using System.Globalization;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Regulacion;

/// <summary>Ámbito de aplicación de un feriado en el calendario de la caja.</summary>
public enum AmbitoFeriado
{
    Nacional,
    Local,
}

/// <summary>Resultado de corregir un feriado: versión nueva y versión anterior cerrada.</summary>
public sealed record ResultadoCorreccionFeriado(
    Feriado NuevoFeriado,
    Feriado FeriadoAnteriorCerrado);

/// <summary>
/// Día de descanso obligatorio nacional o local registrado con su fecha de descanso efectiva y
/// vigencia histórica (<c>reg_feriado</c>, a).
/// </summary>
public sealed class Feriado
{
    public const int LongitudMaximaNombre = 200;

    private Feriado(
        Guid feriadoId,
        DateOnly fecha,
        string nombre,
        AmbitoFeriado ambito,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid? normaId)
    {
        FeriadoId = feriadoId;
        Fecha = fecha;
        Nombre = nombre;
        Ambito = ambito;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        NormaId = normaId;
    }

    public Guid FeriadoId { get; }
    public DateOnly Fecha { get; }
    public string Nombre { get; }
    public AmbitoFeriado Ambito { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; private set; }
    public Guid? NormaId { get; }

    /// <summary>Crea un feriado nacional o local validando nombre, fecha efectiva y vigencia.</summary>
    public static Resultado<Feriado> Crear(
        Guid feriadoId,
        DateOnly fecha,
        string nombre,
        AmbitoFeriado ambito,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null,
        Guid? normaId = null)
    {
        if (feriadoId == Guid.Empty)
        {
            return Error.Funcional("E-REG-IDENTIFICADOR", "El identificador del feriado es obligatorio.");
        }

        if (normaId is { } idNorma && idNorma == Guid.Empty)
        {
            return Error.Funcional("E-REG-IDENTIFICADOR", "El identificador de la norma de respaldo no es válido.");
        }

        if (!Enum.IsDefined(ambito))
        {
            return Error.Funcional("E-REG-AMBITO", "El ámbito del feriado no es válido.");
        }

        if (fecha == default)
        {
            return Error.Funcional("E-REG-FERIADO-FECHA", "La fecha efectiva de descanso del feriado es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Error.Funcional("E-REG-FERIADO-NOMBRE", "El nombre del feriado es obligatorio.");
        }

        var nombreLimpio = nombre.Trim();
        if (nombreLimpio.Length > LongitudMaximaNombre)
        {
            return Error.Funcional(
                "E-REG-FERIADO-NOMBRE",
                $"El nombre del feriado no supera {LongitudMaximaNombre} caracteres.");
        }

        if (!Enum.IsDefined(ambito))
        {
            return Error.Funcional("E-REG-FERIADO-AMBITO", "El ámbito del feriado debe ser NACIONAL o LOCAL.");
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional("E-REG-VIGENCIA", "La fecha de inicio de vigencia del feriado es obligatoria.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional(
                "E-REG-VIGENCIA",
                "La fecha de fin de vigencia del feriado no puede ser anterior al inicio.");
        }

        return new Feriado(feriadoId, fecha, nombreLimpio, ambito, vigenteDesde, vigenteHasta, normaId);
    }

    /// <summary>Rehidrata un feriado existente desde <c>reg_feriado</c>.</summary>
    public static Feriado Rehidratar(
        Guid feriadoId,
        DateOnly fecha,
        string nombre,
        AmbitoFeriado ambito,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid? normaId) =>
        new(feriadoId, fecha, nombre, ambito, vigenteDesde, vigenteHasta, normaId);

    /// <summary>
    /// Registra la corrección de este feriado cerrando su vigencia actual sin eliminar ni
    /// sobrescribir el registro histórico.
    /// </summary>
    public Resultado<ResultadoCorreccionFeriado> Corregir(
        Guid nuevoFeriadoId,
        DateOnly nuevaFecha,
        string nuevoNombre,
        AmbitoFeriado nuevoAmbito,
        DateOnly nuevoVigenteDesde,
        DateOnly? nuevoVigenteHasta,
        Guid? nuevaNormaId,
        DateOnly? fechaCierreAnterior = null)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(
                CodigosError.Dat004,
                "La vigencia del feriado ya está cerrada y no puede corregirse.");
        }

        if (nuevoFeriadoId == FeriadoId || fechaCierreAnterior < VigenteDesde)
        {
            return Error.Funcional("E-REG-CORRECCION", "La corrección requiere una identidad nueva y un cierre dentro de la vigencia.");
        }

        var creacion = Crear(
            nuevoFeriadoId,
            nuevaFecha,
            nuevoNombre,
            nuevoAmbito,
            nuevoVigenteDesde,
            nuevoVigenteHasta,
            nuevaNormaId);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var nuevo = creacion.Valor;
        var cierreSugerido = fechaCierreAnterior ?? nuevoVigenteDesde.AddDays(-1);
        if (cierreSugerido < VigenteDesde)
        {
            cierreSugerido = VigenteDesde;
        }

        var mismoDiaYAmbito = Fecha == nuevo.Fecha && Ambito == nuevo.Ambito;
        if (mismoDiaYAmbito && nuevo.SeSolapaCon(VigenteDesde, cierreSugerido))
        {
            return Error.Funcional(
                CodigosError.Reg009,
                "Ya existe un feriado vigente para esa fecha y ámbito con vigencia superpuesta.");
        }

        var cierre = DarDeBaja(cierreSugerido);
        if (cierre.EsFallo)
        {
            return cierre.Error;
        }

        return new ResultadoCorreccionFeriado(nuevo, this);
    }

    /// <summary>Da de baja el feriado fijando <c>vigente_hasta</c> sin eliminarlo.</summary>
    public Resultado DarDeBaja(DateOnly vigenteHasta)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(
                CodigosError.Dat004,
                "La vigencia del feriado ya está cerrada.");
        }

        if (vigenteHasta == default || vigenteHasta < VigenteDesde)
        {
            return Error.Funcional(
                "E-REG-VIGENCIA",
                "La fecha de baja no puede ser anterior al inicio de vigencia del feriado.");
        }

        VigenteHasta = vigenteHasta;
        return Resultado.Exito();
    }

    /// <summary>Indica si el feriado está vigente para su fecha efectiva de descanso.</summary>
    public bool EstaVigenteEnSuFecha() =>
        VigenteDesde <= Fecha && (VigenteHasta is null || VigenteHasta.Value >= Fecha);

    /// <summary>Indica si existe solapamiento de vigencia para la misma fecha y ámbito.</summary>
    public bool SeSolapaCon(DateOnly desde, DateOnly? hasta)
    {
        var finNuevo = hasta ?? DateOnly.MaxValue;
        var finExistente = VigenteHasta ?? DateOnly.MaxValue;
        return VigenteDesde <= finNuevo && desde <= finExistente;
    }

    /// <summary>
    /// Determina si desde el 1 de diciembre corresponde emitir el aviso no bloqueante por falta
    /// de feriados cargados para el año siguiente.
    /// </summary>
    public static bool RequiereAvisoAnioSiguiente(DateOnly fechaOperativa, IEnumerable<Feriado> feriados)
    {
        ArgumentNullException.ThrowIfNull(feriados);

        if (fechaOperativa.Month != 12)
        {
            return false;
        }

        var anioSiguiente = fechaOperativa.Year + 1;
        return !feriados.Any(f => f.Fecha.Year == anioSiguiente && f.EstaVigenteEnSuFecha());
    }

    /// <summary>Convierte texto de ámbito a <see cref="AmbitoFeriado"/>.</summary>
    public static Resultado<AmbitoFeriado> ParsearAmbito(string? texto) =>
        (texto ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture) switch
        {
            "NACIONAL" => AmbitoFeriado.Nacional,
            "LOCAL" => AmbitoFeriado.Local,
            _ => Error.Funcional("E-REG-FERIADO-AMBITO", "El ámbito del feriado debe ser NACIONAL o LOCAL."),
        };

    /// <summary>Serializa <see cref="AmbitoFeriado"/> al texto de <c>reg_feriado.ambito</c>.</summary>
    public static string AmbitoATexto(AmbitoFeriado ambito) => ambito switch
    {
        AmbitoFeriado.Nacional => "NACIONAL",
        AmbitoFeriado.Local => "LOCAL",
        _ => throw new ArgumentOutOfRangeException(nameof(ambito), ambito, null),
    };
}
