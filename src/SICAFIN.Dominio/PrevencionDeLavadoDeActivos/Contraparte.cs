using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>Contraparte y su nivel de riesgo actual (<c>pla_contraparte</c>; <c>SCRUM-44</c>).</summary>
public sealed class Contraparte
{
    public const int FrecuenciaMinimaMeses = 1;
    public const int FrecuenciaMaximaMeses = 12;

    private const long Unidad = 1_000_000;
    private const long Divisor = Unidad * Unidad;

    public Contraparte(Guid contraparteId) => ContraparteId = contraparteId;

    private Contraparte(
        Guid contraparteId,
        Guid personaId,
        string tipoRol,
        string? nivelRiesgoActual,
        int frecuenciaActualizacionMeses,
        DateOnly ultimaActualizacion,
        DateOnly desde,
        DateOnly? hasta)
    {
        ContraparteId = contraparteId;
        PersonaId = personaId;
        TipoRol = tipoRol;
        NivelRiesgoActual = nivelRiesgoActual;
        FrecuenciaActualizacionMeses = frecuenciaActualizacionMeses;
        UltimaActualizacion = ultimaActualizacion;
        Desde = desde;
        Hasta = hasta;
    }

    public Guid ContraparteId { get; }

    public Guid PersonaId { get; }

    public string TipoRol { get; } = string.Empty;

    public string? NivelRiesgoActual { get; private set; }

    public int FrecuenciaActualizacionMeses { get; }

    public DateOnly UltimaActualizacion { get; private set; }

    public DateOnly Desde { get; }

    public DateOnly? Hasta { get; }

    public static Resultado<string> ValidarTipoRol(string? tipoRol)
    {
        var normalizado = tipoRol?.Trim().ToUpperInvariant() ?? string.Empty;
        return normalizado is "SOCIO" or "DIGNATARIO" or "EMPLEADO" or "PROVEEDOR"
            ? normalizado
            : Error.Funcional(
                "E-PLA-CONTRAPARTE-ROL",
                "El rol de la contraparte debe ser SOCIO, DIGNATARIO, EMPLEADO o PROVEEDOR.");
    }

    public static Resultado<Contraparte> Crear(
        Guid contraparteId,
        Guid personaId,
        string? tipoRol,
        int frecuenciaActualizacionMeses,
        int maximoMesesNormativo,
        DateOnly fechaOperativa)
    {
        if (contraparteId == Guid.Empty || personaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PLA-CONTRAPARTE-DATOS",
                "Los identificadores de la contraparte son obligatorios.");
        }

        var rolValido = ValidarTipoRol(tipoRol);
        if (rolValido.EsFallo)
        {
            return rolValido.Error;
        }

        var topeMeses = Math.Min(FrecuenciaMaximaMeses, maximoMesesNormativo);
        if (topeMeses < FrecuenciaMinimaMeses ||
            frecuenciaActualizacionMeses < FrecuenciaMinimaMeses ||
            frecuenciaActualizacionMeses > topeMeses)
        {
            return Error.Funcional(
                "E-PLA-CONTRAPARTE-FRECUENCIA",
                $"La frecuencia de actualización debe estar entre {FrecuenciaMinimaMeses} y {topeMeses} meses.");
        }

        if (fechaOperativa == default)
        {
            return Error.Funcional("E-PLA-CONTRAPARTE-FECHA", "La fecha operativa de alta es obligatoria.");
        }

        return new Contraparte(
            contraparteId,
            personaId,
            rolValido.Valor,
            nivelRiesgoActual: null,
            frecuenciaActualizacionMeses,
            ultimaActualizacion: fechaOperativa,
            desde: fechaOperativa,
            hasta: null);
    }

    public static Contraparte Reconstituir(
        Guid contraparteId,
        Guid personaId,
        string tipoRol,
        string? nivelRiesgoActual,
        int frecuenciaActualizacionMeses,
        DateOnly ultimaActualizacion,
        DateOnly desde,
        DateOnly? hasta) =>
        new(
            contraparteId,
            personaId,
            tipoRol,
            nivelRiesgoActual,
            frecuenciaActualizacionMeses,
            ultimaActualizacion,
            desde,
            hasta);

    /// <summary>Inicia la debida diligencia evaluando la procedencia de la modalidad simplificada y el plazo hábil.</summary>
    public Resultado<DebidaDiligencia> IniciarDiligencia(
        Guid ddId,
        string? tipo,
        string? disparador,
        string? medidas,
        DateOnly fecha,
        int diasProrrogaUafe,
        bool coincidenciaEnListas,
        bool esPep,
        bool existeSospecha,
        Guid analistaId,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null)
    {
        if (ContraparteId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-CONTRAPARTE-DATOS", "La contraparte no es válida.");
        }

        var tipoValido = DebidaDiligencia.ValidarTipo(tipo);
        if (tipoValido.EsFallo)
        {
            return tipoValido.Error;
        }

        if (!coincidenciaEnListas &&
            tipoValido.Valor == "SIMPLIFICADA" &&
            (esPep || existeSospecha || NivelRiesgoActual is "MEDIO" or "ALTO"))
        {
            return Error.Funcional(
                "E-PLA-DILIGENCIA-REFORZADA-REQUERIDA",
                "La debida diligencia simplificada no procede ante condición PEP, sospecha o nivel de riesgo medio o alto.");
        }

        return DebidaDiligencia.Crear(
            ddId,
            ContraparteId,
            tipoValido.Valor,
            fecha,
            diasProrrogaUafe,
            bloqueaOperaciones: coincidenciaEnListas,
            disparador,
            medidas,
            resultado: coincidenciaEnListas ? "NO_CONFORME" : null,
            analistaId,
            feriadosVigentes);
    }

    /// <summary>Calcula el perfil y actualiza el nivel únicamente después de validar todos los factores.</summary>
    public Resultado<PerfilRiesgo> Perfilar(
        DateOnly fecha,
        int metodologiaVersion,
        IReadOnlyCollection<(Guid FactorId, long Probabilidad, long Impacto, long Peso)> factores)
    {
        ArgumentNullException.ThrowIfNull(factores);
        if (ContraparteId == Guid.Empty || fecha == default || metodologiaVersion < 0)
        {
            return Error.Funcional("E-PLA-PERFIL-DATOS", "La contraparte, la fecha o la metodología del perfil no son válidas.");
        }

        long sumaPesos = 0;
        Int128 sumaProductos = 0;
        var identificadores = new HashSet<Guid>();
        var detalles = new List<DetallePerfilRiesgo>(factores.Count);
        foreach (var (factorId, probabilidad, impacto, peso) in factores)
        {
            if (factorId == Guid.Empty || !identificadores.Add(factorId) || probabilidad is < 0 or > Unidad ||
                impacto is < 0 or > Unidad || peso is < 0 or > Unidad)
            {
                return Error.Funcional("E-PLA-PERFIL-FACTOR", "Los valores o identificadores del factor de riesgo no son válidos.");
            }

            sumaPesos += peso;
            if (sumaPesos > Unidad)
            {
                return Error.Funcional("E-PLA-PERFIL-PESO", "La suma de los pesos debe ser igual a un millón.");
            }

            Int128 producto = (Int128)probabilidad * impacto * peso;
            sumaProductos += producto;
            var ponderado = checked((long)((producto + (Divisor / 2)) / Divisor));
            detalles.Add(new DetallePerfilRiesgo(factorId, probabilidad, impacto, ponderado));
        }

        var total = checked((long)((sumaProductos + (Divisor / 2)) / Divisor));
        if (sumaPesos != Unidad || total > Unidad)
        {
            return Error.Funcional("E-PLA-PERFIL-PESO", "La suma de los pesos debe ser igual a un millón y el puntaje no debe excederlo.");
        }

        var nivel = total <= 333_333 ? "BAJO" : total <= 666_666 ? "MEDIO" : "ALTO";
        var perfil = new PerfilRiesgo(Guid.CreateVersion7(), ContraparteId, fecha, metodologiaVersion, total, nivel, detalles.AsReadOnly());
        NivelRiesgoActual = nivel;
        UltimaActualizacion = fecha;
        return perfil;
    }
}

/// <summary>Perfil calculado para su registro.</summary>
public sealed record PerfilRiesgo(Guid PerfilRiesgoId, Guid ContraparteId, DateOnly Fecha, int MetodologiaVersion,
    long PuntajeTotal, string Nivel, IReadOnlyList<DetallePerfilRiesgo> Detalles);

/// <summary>Detalle calculado de un factor de riesgo.</summary>
public sealed record DetallePerfilRiesgo(Guid FactorId, long Probabilidad, long Impacto, long ValorPonderado);
