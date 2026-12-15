using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Credito;

/// <summary>Canales permitidos para ejecutar el desembolso de un crédito.</summary>
public enum CanalDesembolsoCredito
{
    /// <summary>Acreditación directa del neto en la cuenta de ahorro a la vista del socio.</summary>
    CuentaAhorro,

    /// <summary>Orden de pago no en efectivo desde cuenta institucional ante umbral RESU.</summary>
    OrdenPagoNoEfectivo,

    /// <summary>Entrega en efectivo por caja con turno abierto (<c>R-01</c>) y control PLA (<c>EFECTIVO_MAXIMO</c>).</summary>
    Efectivo,
}

/// <summary>
/// Registro de desembolso vinculado a un crédito vigente (<c>cre_desembolso</c>).
/// </summary>
public sealed class DesembolsoCredito
{
    private DesembolsoCredito(
        Guid desembolsoId,
        Guid creditoId,
        Guid transaccionId,
        Guid cuentaAhorroId,
        Dinero valorBruto,
        Tasa pctRetencionReserva,
        Dinero valorRetenidoReserva,
        Dinero montoAdicionalNovacion,
        Dinero otrosDescuentos,
        Dinero valorNeto,
        DateOnly fecha)
    {
        DesembolsoId = desembolsoId;
        CreditoId = creditoId;
        TransaccionId = transaccionId;
        CuentaAhorroId = cuentaAhorroId;
        ValorBruto = valorBruto;
        PctRetencionReserva = pctRetencionReserva;
        ValorRetenidoReserva = valorRetenidoReserva;
        MontoAdicionalNovacion = montoAdicionalNovacion;
        OtrosDescuentos = otrosDescuentos;
        ValorNeto = valorNeto;
        Fecha = fecha;
    }

    public Guid DesembolsoId { get; }
    public Guid CreditoId { get; }
    public Guid TransaccionId { get; }
    public Guid CuentaAhorroId { get; }
    public Dinero ValorBruto { get; }
    public Tasa PctRetencionReserva { get; }
    public Dinero ValorRetenidoReserva { get; }
    public Dinero MontoAdicionalNovacion { get; }
    public Dinero OtrosDescuentos { get; }
    public Dinero ValorNeto { get; }
    public DateOnly Fecha { get; }

    /// <summary>Crea y valida un registro de desembolso para <c>cre_desembolso</c>.</summary>
    public static Resultado<DesembolsoCredito> Crear(
        Guid desembolsoId,
        Guid creditoId,
        Guid transaccionId,
        Guid cuentaAhorroId,
        Dinero valorBruto,
        Tasa pctRetencionReserva,
        Dinero otrosDescuentos,
        Dinero montoAdicionalNovacion,
        DateOnly fecha)
    {
        if (desembolsoId == Guid.Empty || creditoId == Guid.Empty || transaccionId == Guid.Empty || cuentaAhorroId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-DESEMBOLSO-ID",
                "El desembolso requiere identificadores válidos de desembolso, crédito, transacción y cuenta.");
        }

        if (valorBruto.Centavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-CRE-MONTO-INVALIDO", "El valor bruto del desembolso debe ser mayor que cero.");
        }

        if (pctRetencionReserva.Millonesimas < 0 || pctRetencionReserva.Millonesimas > 1_000_000L)
        {
            return Error.Funcional("E-CRE-ENCAJE-INVALIDO", "El porcentaje de retención de encaje debe estar entre 0 % y 100 %.");
        }

        if (otrosDescuentos.Centavos is < 0 or > Dinero.MaximoCentavos || montoAdicionalNovacion.Centavos is < 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-CRE-DESCUENTOS-INVALIDOS", "Los descuentos y montos adicionales no pueden ser negativos.");
        }

        if (fecha == default)
        {
            return Error.Funcional("E-CRE-FECHA-DESEMBOLSO", "La fecha operativa del desembolso es obligatoria.");
        }

        var valorRetenido = valorBruto.AplicarTasa(pctRetencionReserva);
        var netoCentavos = valorBruto.Centavos - valorRetenido.Centavos - otrosDescuentos.Centavos + montoAdicionalNovacion.Centavos;
        if (netoCentavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional(
                "E-CRE-NETO-INVALIDO",
                "El valor neto a desembolsar debe ser mayor que cero después de retenciones y descuentos.");
        }

        return new DesembolsoCredito(
            desembolsoId,
            creditoId,
            transaccionId,
            cuentaAhorroId,
            valorBruto,
            pctRetencionReserva,
            valorRetenido,
            montoAdicionalNovacion,
            otrosDescuentos,
            Dinero.DeCentavos(netoCentavos),
            fecha);
    }

    /// <summary>Reconstruye un desembolso desde persistencia confiable.</summary>
    public static DesembolsoCredito Reconstruir(
        Guid desembolsoId,
        Guid creditoId,
        Guid transaccionId,
        Guid cuentaAhorroId,
        Dinero valorBruto,
        Tasa pctRetencionReserva,
        Dinero valorRetenidoReserva,
        Dinero montoAdicionalNovacion,
        Dinero otrosDescuentos,
        Dinero valorNeto,
        DateOnly fecha) =>
        new(
            desembolsoId,
            creditoId,
            transaccionId,
            cuentaAhorroId,
            valorBruto,
            pctRetencionReserva,
            valorRetenidoReserva,
            montoAdicionalNovacion,
            otrosDescuentos,
            valorNeto,
            fecha);
}
