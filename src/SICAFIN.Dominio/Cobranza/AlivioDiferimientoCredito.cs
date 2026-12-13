using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;

namespace SICAFIN.Dominio.Cobranza;

/// <summary>Tipos de período de gracia permitidos por <c>cre_credito_alivio.periodo_gracia</c> (Tabla 69 SEPS).</summary>
public enum PeriodoGraciaAlivio
{
    /// <summary>Gracia solo de capital (<c>K</c>).</summary>
    Capital,

    /// <summary>Gracia solo de interés (<c>I</c>).</summary>
    Interes,

    /// <summary>Gracia de capital e interés (<c>KI</c>).</summary>
    CapitalEInteres,

    /// <summary>Sin período de gracia (<c>N</c>).</summary>
    Ninguno,
}

/// <summary>Cuota con fecha de vencimiento trasladada por diferimiento extraordinario (<c>JPRFM-2026-051-F</c>).</summary>
public sealed record CuotaDiferida(Guid CuotaId, int Numero, DateOnly VencimientoAnterior, DateOnly NuevoVencimiento);

/// <summary>
/// Registro de diferimiento extraordinario o medida de alivio aplicada a un crédito
/// (<c>cre_credito_alivio</c>; <c>JPRFM-2026-051-F</c> Arts. 4 a 7).
/// </summary>
public sealed class AlivioDiferimientoCredito
{
    /// <summary>Tope legal máximo de diferimiento extraordinario en días calendario (<c>JPRFM-2026-051-F</c>).</summary>
    public const int DiasMaximoDiferimientoExtraordinario = 90;

    private AlivioDiferimientoCredito(
        Guid creditoId,
        Guid medidaId,
        PeriodoGraciaAlivio periodoGracia,
        int numeroPeriodosGracia,
        int diasDiferimiento,
        Dinero condonacionInteres,
        Dinero condonacionMora,
        Dinero condonacionGastosLegales,
        Dinero condonacionDemandaJudicial,
        Guid resolucionId,
        Guid archivoId,
        IReadOnlyList<CuotaDiferida> cuotasDiferidas,
        DateOnly nuevaFechaVencimientoCredito)
    {
        CreditoId = creditoId;
        MedidaId = medidaId;
        PeriodoGracia = periodoGracia;
        NumeroPeriodosGracia = numeroPeriodosGracia;
        DiasDiferimiento = diasDiferimiento;
        CondonacionInteres = condonacionInteres;
        CondonacionMora = condonacionMora;
        CondonacionGastosLegales = condonacionGastosLegales;
        CondonacionDemandaJudicial = condonacionDemandaJudicial;
        ResolucionId = resolucionId;
        ArchivoId = archivoId;
        CuotasDiferidas = cuotasDiferidas;
        NuevaFechaVencimientoCredito = nuevaFechaVencimientoCredito;
    }

    public Guid CreditoId { get; }
    public Guid MedidaId { get; }
    public PeriodoGraciaAlivio PeriodoGracia { get; }
    public int NumeroPeriodosGracia { get; }
    public int DiasDiferimiento { get; }
    public Dinero CondonacionInteres { get; }
    public Dinero CondonacionMora { get; }
    public Dinero CondonacionGastosLegales { get; }
    public Dinero CondonacionDemandaJudicial { get; }
    public Guid ResolucionId { get; }
    public Guid ArchivoId { get; }
    public IReadOnlyList<CuotaDiferida> CuotasDiferidas { get; }
    public DateOnly NuevaFechaVencimientoCredito { get; }

    /// <summary>
    /// Valida y calcula la reprogramación manual por diferimiento extraordinario (<c>JPRFM-2026-051-F</c>):
    /// hasta 90 días, una sola vez por deudor, cuotas trasladadas al final sin interés ordinario, mora ni cargos
    /// adicionales durante el período, preservando calificación y provisiones.
    /// </summary>
    public static Resultado<AlivioDiferimientoCredito> AplicarDiferimientoExtraordinario(
        Dominio.Credito.Credito credito,
        MedidaAlivio medida,
        DateOnly fechaOperativa,
        int diasDiferimiento,
        Guid resolucionId,
        Guid archivoEvidenciaId,
        bool deudorTieneDiferimientoPrevio,
        bool evaluacionAfectacionRealizada,
        bool tablaInformadaAlDeudor,
        bool aceptacionEscritaDeudor,
        PeriodoGraciaAlivio periodoGracia = PeriodoGraciaAlivio.CapitalEInteres)
    {
        ArgumentNullException.ThrowIfNull(credito);
        ArgumentNullException.ThrowIfNull(medida);

        if (credito.Estado != EstadoCredito.Vigente)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-ESTADO",
                "Solo un crédito en estado VIGENTE puede recibir diferimiento extraordinario.");
        }

        if (fechaOperativa < medida.AplicableDesde
            || (medida.AplicableHasta is { } hasta && fechaOperativa > hasta))
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-MEDIDA-NO-VIGENTE",
                "La medida de alivio seleccionada no se encuentra vigente para la fecha operativa actual.");
        }

        if (diasDiferimiento <= 0 || diasDiferimiento > DiasMaximoDiferimientoExtraordinario)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-MAX-90-DIAS",
                $"El diferimiento extraordinario debe estar entre 1 y {DiasMaximoDiferimientoExtraordinario} días (JPRFM-2026-051-F).");
        }

        if (deudorTieneDiferimientoPrevio)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-UNICO-POR-DEUDOR",
                "El deudor ya registra un diferimiento extraordinario; la norma permite aplicarlo una sola vez por deudor.");
        }

        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-RESOLUCION",
                "El diferimiento extraordinario requiere la resolución del órgano competente.");
        }

        if (archivoEvidenciaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-EVIDENCIA",
                "El diferimiento extraordinario requiere archivar la evidencia documental en el expediente.");
        }

        if (!evaluacionAfectacionRealizada || !tablaInformadaAlDeudor || !aceptacionEscritaDeudor)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-REQUISITOS",
                "Para diferir el crédito se exige evaluación de afectación, tabla informada y aceptación escrita del deudor.");
        }

        var cuotasPendientes = credito.Cuotas
            .Where(static c => c.Estado != EstadoCuotaCredito.Pagada)
            .OrderBy(static c => c.Numero)
            .ToArray();

        if (cuotasPendientes.Length == 0)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-SIN-CUOTAS",
                "El crédito no tiene cuotas pendientes por diferir.");
        }

        var cuotasDiferidas = new List<CuotaDiferida>(cuotasPendientes.Length);
        var nuevaFechaVencimiento = credito.FechaVencimiento;

        foreach (var cuota in cuotasPendientes)
        {
            var nuevoVencimiento = cuota.Vencimiento.AddDays(diasDiferimiento);
            if (nuevoVencimiento > nuevaFechaVencimiento)
            {
                nuevaFechaVencimiento = nuevoVencimiento;
            }

            cuotasDiferidas.Add(new CuotaDiferida(
                cuota.CuotaId,
                cuota.Numero,
                cuota.Vencimiento,
                nuevoVencimiento));
        }

        var limiteTreintaAnios = credito.FechaConcesion.AddYears(30);
        if (nuevaFechaVencimiento > limiteTreintaAnios)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-PLAZO-MAXIMO",
                "El traslado de cuotas supera el plazo máximo permitido de 30 años desde la concesión.");
        }

        if (!Enum.IsDefined(periodoGracia))
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-GRACIA",
                "La modalidad de período de gracia indicada para el alivio financiero no es válida.");
        }

        var periodosGracia = periodoGracia == PeriodoGraciaAlivio.Ninguno
            ? 0
            : Math.Max(1, (int)Math.Ceiling(diasDiferimiento / 30.0));

        return new AlivioDiferimientoCredito(
            credito.CreditoId,
            medida.MedidaId,
            periodoGracia,
            periodosGracia,
            diasDiferimiento,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            resolucionId,
            archivoEvidenciaId,
            cuotasDiferidas,
            nuevaFechaVencimiento);
    }

    public string PeriodoGraciaComoTexto() => PeriodoGracia switch
    {
        PeriodoGraciaAlivio.Capital => "K",
        PeriodoGraciaAlivio.Interes => "I",
        PeriodoGraciaAlivio.CapitalEInteres => "KI",
        PeriodoGraciaAlivio.Ninguno => "N",
        _ => throw new InvalidOperationException("Período de gracia no soportado."),
    };
}
