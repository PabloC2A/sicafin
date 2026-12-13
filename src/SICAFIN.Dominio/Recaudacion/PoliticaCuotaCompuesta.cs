using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;

namespace SICAFIN.Dominio.Recaudacion;

/// <summary>Destino económico al que se aplica una porción de una recaudación compuesta.</summary>
public enum TipoDestinoRecaudacion
{
    Ahorro,
    AportacionPatrimonial,
    FondoInstitucional,
    CargoSocio,
}

/// <summary>Regla de cálculo determinista de un destino dentro de una política de cuota compuesta.</summary>
public enum ModoReglaCuota
{
    ValorFijo,
    Porcentaje,
    Remanente,
}

/// <summary>Renglón ordenado de distribución de una cuota compuesta (<c>rec_politica_cuota_regla</c>).</summary>
public sealed record ReglaDistribucionCuota(
    int Orden,
    TipoDestinoRecaudacion TipoDestino,
    ModoReglaCuota Modo,
    Dinero? ValorFijo = null,
    long? PorcentajeMillonesimas = null,
    Guid? DestinoId = null);

/// <summary>Importe asignado a un destino económico concreto tras ejecutar la distribución.</summary>
public sealed record AplicacionRecaudacion(
    TipoDestinoRecaudacion TipoDestino,
    Dinero Monto,
    Guid? DestinoId = null);

/// <summary>
/// Política versionada e institucional para distribuir una sola recaudación compuesta del socio
/// entre múltiples destinos económicos (ahorro, aportaciones patrimoniales, fondos o cargos)
/// sin incrustar reglas particulares de ninguna caja en el código.
/// </summary>
public sealed class PoliticaCuotaCompuesta
{
    private const long BasePorcentajeMillonesimas = 100_000_000L;

    private PoliticaCuotaCompuesta(
        Guid politicaCuotaId,
        string codigo,
        int numeroVersion,
        Dinero montoReferencial,
        IReadOnlyList<ReglaDistribucionCuota> reglas)
    {
        PoliticaCuotaId = politicaCuotaId;
        Codigo = codigo;
        NumeroVersion = numeroVersion;
        MontoReferencial = montoReferencial;
        Reglas = Array.AsReadOnly([.. reglas]);
    }

    public Guid PoliticaCuotaId { get; }
    public string Codigo { get; }
    public int NumeroVersion { get; }
    public Dinero MontoReferencial { get; }
    public IReadOnlyList<ReglaDistribucionCuota> Reglas { get; }

    public static Resultado<PoliticaCuotaCompuesta> Crear(
        Guid politicaCuotaId,
        string codigo,
        int numeroVersion,
        Dinero montoReferencial,
        IReadOnlyList<ReglaDistribucionCuota> reglas)
    {
        ArgumentNullException.ThrowIfNull(reglas);
        if (politicaCuotaId == Guid.Empty || string.IsNullOrWhiteSpace(codigo) || numeroVersion < 1)
        {
            return Error.Funcional("E-REC-POLITICA", "La política de cuota compuesta requiere identificador, código y versión válidos.");
        }

        if (montoReferencial.Centavos <= 0 || reglas.Count == 0)
        {
            return Error.Funcional("E-REC-REGLAS", "La política de cuota requiere un monto referencial positivo y al menos una regla.");
        }

        var ordenes = new HashSet<int>();
        var remanentes = 0;
        long sumaPorcentajes = 0;
        foreach (var r in reglas)
        {
            if (r.Orden < 1 || !ordenes.Add(r.Orden))
            {
                return Error.Funcional("E-REC-ORDEN", "Cada regla de distribución debe tener un orden único mayor o igual a 1.");
            }

            switch (r.Modo)
            {
                case ModoReglaCuota.ValorFijo when r.ValorFijo is null || r.ValorFijo.Value.Centavos <= 0:
                    return Error.Funcional("E-REC-VALOR-FIJO", "Las reglas de valor fijo requieren un monto positivo.");
                case ModoReglaCuota.Porcentaje when r.PorcentajeMillonesimas is null or <= 0 or > BasePorcentajeMillonesimas:
                    return Error.Funcional("E-REC-PORCENTAJE", "El porcentaje debe estar entre 0 y 100 %.");
                case ModoReglaCuota.Porcentaje:
                    sumaPorcentajes = checked(sumaPorcentajes + r.PorcentajeMillonesimas!.Value);
                    break;
                case ModoReglaCuota.Remanente:
                    remanentes++;
                    break;
            }
        }

        if (remanentes > 1)
        {
            return Error.Funcional("E-REC-REMANENTE", "Solo puede existir una regla de tipo remanente por política.");
        }

        if (sumaPorcentajes > BasePorcentajeMillonesimas)
        {
            return Error.Funcional("E-REC-PORCENTAJE", "La suma de porcentajes no puede superar el 100 %.");
        }

        var ordenadas = reglas.OrderBy(static r => r.Orden).ToArray();
        return new PoliticaCuotaCompuesta(politicaCuotaId, codigo.Trim(), numeroVersion, montoReferencial, ordenadas);
    }

    /// <summary>
    /// Distribuye <paramref name="montoRecaudado"/> respetando prioridad de orden y garantizando
    /// conservación exacta del importe al centavo (<see cref="ConciliacionCobro"/>).
    /// </summary>
    public Resultado<IReadOnlyList<AplicacionRecaudacion>> Distribuir(Dinero montoRecaudado)
    {
        if (montoRecaudado.Centavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-REC-MONTO", "El monto recaudado debe ser mayor que cero.");
        }

        var pendiente = montoRecaudado.Centavos;
        var aplicaciones = new List<AplicacionRecaudacion>(Reglas.Count);
        ReglaDistribucionCuota? reglaRemanente = null;

        foreach (var regla in Reglas)
        {
            if (regla.Modo == ModoReglaCuota.Remanente)
            {
                reglaRemanente = regla;
                continue;
            }

            if (pendiente == 0)
            {
                break;
            }

            long objetivo = regla.Modo switch
            {
                ModoReglaCuota.ValorFijo => regla.ValorFijo!.Value.Centavos,
                ModoReglaCuota.Porcentaje => checked((long)((Int128)montoRecaudado.Centavos * regla.PorcentajeMillonesimas!.Value / BasePorcentajeMillonesimas)),
                _ => 0L,
            };

            var aplicado = Math.Min(pendiente, objetivo);
            if (aplicado > 0)
            {
                aplicaciones.Add(new AplicacionRecaudacion(regla.TipoDestino, Dinero.DeCentavos(aplicado), regla.DestinoId));
                pendiente -= aplicado;
            }
        }

        if (pendiente > 0)
        {
            if (reglaRemanente is null)
            {
                return Error.Funcional(
                    "E-REC-EXCEDENTE-SIN-DESTINO",
                    "Existe un excedente sin regla de remanente configurada en la política de cuota.");
            }

            aplicaciones.Add(new AplicacionRecaudacion(reglaRemanente.TipoDestino, Dinero.DeCentavos(pendiente), reglaRemanente.DestinoId));
            pendiente = 0;
        }

        var concil = ConciliacionCobro.Validar(montoRecaudado.Centavos, aplicaciones.Select(static a => a.Monto.Centavos));
        if (concil.EsFallo)
        {
            return concil.Error;
        }

        return aplicaciones;
    }
}
