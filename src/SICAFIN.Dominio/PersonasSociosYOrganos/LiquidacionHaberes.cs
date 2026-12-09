using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Estado operativo derivado de una liquidación de haberes (<c>per_liquidacion_haberes</c>; <c>SCRUM-77</c>).</summary>
public enum EstadoLiquidacionHaberes
{
    /// <summary>Liquidación calculada y registrada, pendiente de pago o cierre definitivo.</summary>
    Pendiente,

    /// <summary>Liquidación pagada o compensada en su totalidad con cierre de cuenta.</summary>
    Pagada,
}

/// <summary>
/// Desglose exacto en centavos (<see cref="Dinero"/>) de la compensación de haberes contra deudas,
/// cargos pendientes y retenciones por garantía (<c>CU-D3.6 / SCRUM-77</c>).
/// </summary>
public sealed record DesgloseLiquidacionHaberes(
    Dinero SaldoAhorro,
    Dinero InteresPendiente,
    Dinero HaberesBrutos,
    Dinero RetencionGarantia,
    Dinero DeudaCreditos,
    Dinero DeudaCargos,
    Dinero DeudasTotales,
    Dinero DeudasCompensadas,
    Dinero SaldoDeudaEnCobranza,
    Dinero ValorNeto);

/// <summary>
/// Raíz de agregado <c>LiquidacionHaberes</c> (<c>per_liquidacion_haberes</c>; <c>CU-D3.6 / SCRUM-77</c>).
/// Calcula en aritmética entera de centavos la compensación de ahorro e interés devengado contra deudas
/// y retenciones por garantía, garantizando <c>ValorNeto &gt;= 0</c> y controlando el pago/entrega.
/// </summary>
public sealed class LiquidacionHaberes
{
    /// <summary>Monto máximo permitido por las restricciones <c>CHECK</c> de SQLite en centavos.</summary>
    public const long MontoMaximoCentavos = Dinero.MaximoCentavos;

    /// <summary>Plazo por defecto del estatuto para el pago de haberes cuando no se parametrizó otro valor.</summary>
    public const int PlazoEstatutoDefectoDias = 30;

    private LiquidacionHaberes(
        Guid liquidacionId,
        Guid socioId,
        DateOnly fechaPerdidaCalidad,
        Dinero saldoAhorro,
        Dinero interesPendiente,
        Dinero deudasCompensadas,
        Dinero valorNeto,
        DateOnly fechaLimite,
        DateOnly? fechaPago,
        Guid? transaccionId,
        Dinero? retencionGarantia = null,
        Dinero? saldoDeudaEnCobranza = null)
    {
        LiquidacionId = liquidacionId;
        SocioId = socioId;
        FechaPerdidaCalidad = fechaPerdidaCalidad;
        SaldoAhorro = saldoAhorro;
        InteresPendiente = interesPendiente;
        RetencionGarantia = retencionGarantia ?? Dinero.Cero;
        DeudasCompensadas = deudasCompensadas;
        SaldoDeudaEnCobranza = saldoDeudaEnCobranza ?? Dinero.Cero;
        ValorNeto = valorNeto;
        FechaLimite = fechaLimite;
        FechaPago = fechaPago;
        TransaccionId = transaccionId;
    }

    /// <summary>Identificador único de la liquidación (<c>per_liquidacion_haberes.liquidacion_id</c>).</summary>
    public Guid LiquidacionId { get; }

    /// <summary>Identificador único del socio dado de baja (<c>per_liquidacion_haberes.socio_id</c>).</summary>
    public Guid SocioId { get; }

    /// <summary>Fecha en que el socio perdió la calidad de activo (<c>fecha_perdida_calidad</c>).</summary>
    public DateOnly FechaPerdidaCalidad { get; }

    /// <summary>Saldo de ahorro del socio al momento de liquidar (<c>saldo_ahorro</c>).</summary>
    public Dinero SaldoAhorro { get; }

    /// <summary>Interés devengado y capitalizado hasta la fecha de liquidación (<c>interes_pendiente</c>).</summary>
    public Dinero InteresPendiente { get; }

    /// <summary>Monto retenido por garantías vigentes que respaldan créditos activos.</summary>
    public Dinero RetencionGarantia { get; }

    /// <summary>Monto de deudas y cargos compensados con los haberes (<c>deudas_compensadas</c>).</summary>
    public Dinero DeudasCompensadas { get; }

    /// <summary>Remanente de deuda no cubierto por haberes que permanece en cobranza.</summary>
    public Dinero SaldoDeudaEnCobranza { get; }

    /// <summary>Valor neto a pagar al socio o beneficiario, nunca negativo (<c>valor_neto</c>).</summary>
    public Dinero ValorNeto { get; }

    /// <summary>Total de haberes brutos (<c>SaldoAhorro + InteresPendiente</c>).</summary>
    public Dinero HaberesBrutos => SaldoAhorro + InteresPendiente;

    /// <summary>Fecha límite de pago según el plazo del estatuto (<c>fecha_limite</c>).</summary>
    public DateOnly FechaLimite { get; }

    /// <summary>Fecha efectiva de pago o cierre definitivo (<c>fecha_pago</c>).</summary>
    public DateOnly? FechaPago { get; private set; }

    /// <summary>Transacción de tesorería asociada al pago cuando <see cref="ValorNeto"/> es mayor a cero (<c>transaccion_id</c>).</summary>
    public Guid? TransaccionId { get; private set; }

    /// <summary>Estado operativo derivado de la liquidación.</summary>
    public EstadoLiquidacionHaberes Estado =>
        FechaPago.HasValue ? EstadoLiquidacionHaberes.Pagada : EstadoLiquidacionHaberes.Pendiente;

    /// <summary>Calcula el desglose exacto de haberes, retenciones, deudas compensadas, saldo en cobranza y neto.</summary>
    public static Resultado<DesgloseLiquidacionHaberes> CalcularDesglose(
        Dinero saldoAhorro,
        Dinero interesPendiente,
        Dinero deudaCreditos,
        Dinero deudaCargos,
        Dinero retencionGarantia)
    {
        if (saldoAhorro.Centavos < 0 || saldoAhorro.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-PER-LIQ-SALDO-INVALIDO",
                "El saldo de ahorro para liquidación no puede ser negativo ni superar el máximo permitido.");
        }

        if (interesPendiente.Centavos < 0 || interesPendiente.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-PER-LIQ-INTERES-INVALIDO",
                "El interés pendiente para liquidación no puede ser negativo ni superar el máximo permitido.");
        }

        if (deudaCreditos.Centavos < 0 || deudaCreditos.Centavos > MontoMaximoCentavos
            || deudaCargos.Centavos < 0 || deudaCargos.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-PER-LIQ-DEUDA-INVALIDA",
                "Las deudas o cargos del socio no pueden ser negativos ni superar el máximo permitido.");
        }

        if (retencionGarantia.Centavos < 0 || retencionGarantia.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-PER-LIQ-RETENCION-INVALIDA",
                "La retención por garantía no puede ser negativa ni superar el máximo permitido.");
        }

        Int128 haberesBrutos128 = (Int128)saldoAhorro.Centavos + interesPendiente.Centavos;
        Int128 deudasTotales128 = (Int128)deudaCreditos.Centavos + deudaCargos.Centavos;
        if (haberesBrutos128 > MontoMaximoCentavos || deudasTotales128 > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-PER-LIQ-MONTO-EXCEDIDO",
                "El cálculo de haberes o deudas supera el monto máximo soportado.");
        }

        var haberesBrutos = (long)haberesBrutos128;
        var deudasTotales = (long)deudasTotales128;

        var retencionEfectiva = Math.Min(retencionGarantia.Centavos, haberesBrutos);
        var haberesDisponibles = haberesBrutos - retencionEfectiva;

        // Flujo 2a (CA-2): si las deudas superan los haberes disponibles, el neto es cero
        // y la diferencia permanece en cobranza (CU-D6.1).
        var deudasCompensadas = Math.Min(haberesDisponibles, deudasTotales);
        var saldoDeudaEnCobranza = deudasTotales - deudasCompensadas;
        var valorNeto = haberesDisponibles - deudasCompensadas;

        return new DesgloseLiquidacionHaberes(
            SaldoAhorro: saldoAhorro,
            InteresPendiente: interesPendiente,
            HaberesBrutos: Dinero.DeCentavos(haberesBrutos),
            RetencionGarantia: Dinero.DeCentavos(retencionEfectiva),
            DeudaCreditos: deudaCreditos,
            DeudaCargos: deudaCargos,
            DeudasTotales: Dinero.DeCentavos(deudasTotales),
            DeudasCompensadas: Dinero.DeCentavos(deudasCompensadas),
            SaldoDeudaEnCobranza: Dinero.DeCentavos(saldoDeudaEnCobranza),
            ValorNeto: Dinero.DeCentavos(valorNeto));
    }

    /// <summary>
    /// Crea una liquidación de haberes para un socio dado de baja aplicando la compensación de deudas
    /// y determinando la fecha límite de pago según el estatuto (<c>CU-D3.6</c>).
    /// </summary>
    public static Resultado<LiquidacionHaberes> Crear(
        Guid liquidacionId,
        Guid socioId,
        DateOnly fechaPerdidaCalidad,
        Dinero saldoAhorro,
        Dinero interesPendiente,
        Dinero deudaCreditos,
        Dinero deudaCargos,
        Dinero retencionGarantia,
        DateOnly fechaLimite)
    {
        if (liquidacionId == Guid.Empty || socioId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-LIQ-ID",
                "El identificador de la liquidación y del socio es obligatorio.");
        }

        if (fechaPerdidaCalidad == default || fechaLimite == default || fechaLimite < fechaPerdidaCalidad)
        {
            return Error.Funcional(
                "E-PER-LIQ-FECHA-LIMITE",
                "La fecha límite de pago no puede ser anterior a la fecha de pérdida de calidad de socio.");
        }

        var desgloseRes = CalcularDesglose(
            saldoAhorro,
            interesPendiente,
            deudaCreditos,
            deudaCargos,
            retencionGarantia);
        if (desgloseRes.EsFallo)
        {
            return desgloseRes.Error;
        }

        var d = desgloseRes.Valor;
        return new LiquidacionHaberes(
            liquidacionId,
            socioId,
            fechaPerdidaCalidad,
            d.SaldoAhorro,
            d.InteresPendiente,
            d.DeudasCompensadas,
            d.ValorNeto,
            fechaLimite,
            fechaPago: null,
            transaccionId: null,
            d.RetencionGarantia,
            d.SaldoDeudaEnCobranza);
    }

    /// <summary>
    /// Registra el pago o entrega definitiva de la liquidación (<c>LiquidacionHaberes.pagar</c>; <c>CU-D3.6</c>).
    /// Cuando <see cref="ValorNeto"/> es mayor a cero exige el identificador de la transacción contabilizada.
    /// </summary>
    public Resultado Pagar(DateOnly fechaPago, Guid? transaccionId)
    {
        if (FechaPago.HasValue)
        {
            return Error.Funcional(
                "E-PER-LIQ-YA-PAGADA",
                "La liquidación de haberes ya fue pagada y cerrada.");
        }

        if (fechaPago == default || fechaPago < FechaPerdidaCalidad)
        {
            return Error.Funcional(
                "E-PER-LIQ-FECHA-PAGO",
                "La fecha de pago no puede ser anterior a la fecha de pérdida de calidad de socio.");
        }

        if (ValorNeto.Centavos > 0)
        {
            if (transaccionId is null || transaccionId.Value == Guid.Empty)
            {
                return Error.Funcional(
                    "E-PER-LIQ-TRANSACCION-REQUERIDA",
                    "El pago de un valor neto positivo requiere una transacción contabilizada asociada.");
            }
        }
        else if (transaccionId is { } tid && tid == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-LIQ-TRANSACCION-INVALIDA",
                "El identificador de la transacción no puede ser vacío.");
        }

        FechaPago = fechaPago;
        TransaccionId = ValorNeto.Centavos > 0 ? transaccionId : null;
        return Resultado.Exito();
    }

    /// <summary>Reconstruye una liquidación persistida en <c>per_liquidacion_haberes</c>.</summary>
    public static LiquidacionHaberes Reconstruir(
        Guid liquidacionId,
        Guid socioId,
        DateOnly fechaPerdidaCalidad,
        Dinero saldoAhorro,
        Dinero interesPendiente,
        Dinero deudasCompensadas,
        Dinero valorNeto,
        DateOnly fechaLimite,
        DateOnly? fechaPago,
        Guid? transaccionId,
        Dinero? retencionGarantia = null,
        Dinero? saldoDeudaEnCobranza = null) =>
        new(
            liquidacionId,
            socioId,
            fechaPerdidaCalidad,
            saldoAhorro,
            interesPendiente,
            deudasCompensadas,
            valorNeto,
            fechaLimite,
            fechaPago,
            transaccionId,
            retencionGarantia ?? Dinero.DeCentavos(Math.Max(0L, checked(saldoAhorro.Centavos + interesPendiente.Centavos - deudasCompensadas.Centavos - valorNeto.Centavos))),
            saldoDeudaEnCobranza);
}
