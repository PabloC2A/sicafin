using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Credito;

/// <summary>Each source or allocation must be positive and the total must reconcile to the cent.</summary>
public static class ConciliacionCobro
{
    public static Resultado Validar(long totalCentavos, IEnumerable<long> importesCentavos)
    {
        ArgumentNullException.ThrowIfNull(importesCentavos);
        if (totalCentavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-CRE-PAGO-MONTO-INVALIDO", "El total del cobro está fuera del intervalo permitido.");
        }

        var pendiente = totalCentavos;
        foreach (var importe in importesCentavos)
        {
            if (importe <= 0 || importe > pendiente)
            {
                return Descuadre();
            }

            pendiente -= importe;
        }

        return pendiente == 0 ? Resultado.Exito() : Descuadre();
    }

    private static Error Descuadre() => Error.Funcional("E-CRE-PAGO-SUMA-DETALLE",
        "Los importes del cobro deben ser positivos y coincidir exactamente con el total.");
}
