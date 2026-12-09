using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Comun;

/// <summary>
/// Resultado de evaluar si una operación financiera requiere doble firma (<c>R-03</c>),
/// está pendiente de solicitud de aprobación o cuenta con un aprobador válido.
/// </summary>
public sealed record DecisionDobleFirma(bool RequiereCrearSolicitud, Guid? AprobadorEfectivo);

/// <summary>
/// Colaborador transversal de doble firma (<c>R-03</c>): centraliza la regla de umbral por tipo de
/// transacción y la verificación maker-checker para evitar duplicación en los servicios transaccionales.
/// </summary>
public static class EvaluadorDobleFirma
{
    /// <summary>
    /// Determina si una operación con <paramref name="tipo"/> y <paramref name="monto"/> exige doble firma.
    /// </summary>
    public static bool RequiereAprobacion(
        TipoTransaccion tipo,
        Dinero monto,
        Dinero? umbralAlternativo = null)
    {
        ArgumentNullException.ThrowIfNull(tipo);

        if (!tipo.RequiereDobleFirma)
        {
            return false;
        }

        var umbral = umbralAlternativo ?? tipo.MontoDobleFirma;
        return umbral.Centavos == 0 || monto.Centavos >= umbral.Centavos;
    }

    /// <summary>
    /// Evalúa si se debe crear una nueva solicitud de doble firma o continuar la ejecución,
    /// verificando separación de funciones cuando existe aprobador explícito.
    /// </summary>
    public static Resultado<DecisionDobleFirma> Evaluar(
        TipoTransaccion tipo,
        Dinero monto,
        Guid solicitanteId,
        Guid? solicitudAprobacionId,
        Guid? aprobadoPor,
        Dinero? umbralAlternativo = null)
    {
        var requiere = RequiereAprobacion(tipo, monto, umbralAlternativo);
        if (requiere && solicitudAprobacionId is null)
        {
            return new DecisionDobleFirma(RequiereCrearSolicitud: true, AprobadorEfectivo: null);
        }

        if (aprobadoPor is { } aprobador && aprobador == solicitanteId)
        {
            return Error.Funcional(
                "E-SEG-DOBLE-FIRMA-MISMO-USUARIO",
                "Quien aprueba una operación de doble firma debe ser distinto de quien la solicita.");
        }

        return new DecisionDobleFirma(RequiereCrearSolicitud: false, AprobadorEfectivo: aprobadoPor);
    }
}
