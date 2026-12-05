using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>Contraparte y su nivel de riesgo actual.</summary>
public sealed class Contraparte
{
    private const long Unidad = 1_000_000;
    private const long Divisor = Unidad * Unidad;

    public Contraparte(Guid contraparteId) => ContraparteId = contraparteId;

    public Guid ContraparteId { get; }

    public string? NivelRiesgoActual { get; private set; }

    /// <summary>Calcula el perfil y actualiza el nivel únicamente después de validar todos los factores.</summary>
    public Resultado<PerfilRiesgo> Perfilar(
        DateOnly fecha,
        int metodologiaVersion,
        IReadOnlyCollection<(Guid FactorId, long Probabilidad, long Impacto, long Peso)> factores)
    {
        ArgumentNullException.ThrowIfNull(factores);
        if (ContraparteId == Guid.Empty || metodologiaVersion < 0)
        {
            return Error.Funcional("E-PLA-PERFIL-DATOS", "La contraparte o la metodología del perfil no es válida.");
        }

        long sumaPesos = 0;
        long total = 0;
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
            var ponderado = (long)((producto + (Divisor / 2)) / Divisor);
            total += ponderado;
            detalles.Add(new DetallePerfilRiesgo(factorId, probabilidad, impacto, ponderado));
        }

        if (sumaPesos != Unidad || total > Unidad)
        {
            return Error.Funcional("E-PLA-PERFIL-PESO", "La suma de los pesos debe ser igual a un millón y el puntaje no debe excederlo.");
        }

        var nivel = total <= 333_333 ? "BAJO" : total <= 666_666 ? "MEDIO" : "ALTO";
        var perfil = new PerfilRiesgo(Guid.CreateVersion7(), ContraparteId, fecha, metodologiaVersion, total, nivel, detalles.AsReadOnly());
        NivelRiesgoActual = nivel;
        return perfil;
    }
}

/// <summary>Perfil calculado para su registro.</summary>
public sealed record PerfilRiesgo(Guid PerfilRiesgoId, Guid ContraparteId, DateOnly Fecha, int MetodologiaVersion,
    long PuntajeTotal, string Nivel, IReadOnlyList<DetallePerfilRiesgo> Detalles);

/// <summary>Detalle calculado de un factor de riesgo.</summary>
public sealed record DetallePerfilRiesgo(Guid FactorId, long Probabilidad, long Impacto, long ValorPonderado);
