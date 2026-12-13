using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RiesgoCrediticio;

/// <summary>
/// Reglas de dominio para verificar la elegibilidad del castigo contable de un crédito
/// (<c>COMYF Art. 207</c>, <c>CUC-2023</c>).
/// </summary>
public static class ReglasCastigoCredito
{
    public const string CodigoErrorNoElegible = "E-CRE-CASTIGO-NO-ELEGIBLE";
    public const string CodigoErrorResolucionInvalida = "E-CRE-CASTIGO-RESOLUCION";

    /// <summary>
    /// Valida que el crédito se encuentre vigente, en categoría <c>E</c>, con provisión del 100 %
    /// sobre su saldo y cumpla antigüedad mínima (<c>&gt;= DIAS_ALERTA_CASTIGO</c>) o incobrabilidad
    /// expresamente autorizada por el órgano directivo.
    /// </summary>
    public static Resultado ValidarElegibilidad(
        string estadoCredito,
        Dinero saldoCapital,
        string? categoriaUltimoCorte,
        Dinero? provisionConstituidaUltimoCorte,
        Dinero? saldoUltimoCorte,
        int diasMora,
        int diasAlertaCastigo,
        bool porIncobrabilidad,
        string? tipoOrganoResolucion)
    {
        if (!string.Equals(estadoCredito, "VIGENTE", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                "Solo se puede castigar un crédito que se encuentra en estado VIGENTE.");
        }

        if (saldoCapital.Centavos <= 0)
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                "El crédito no registra saldo de capital pendiente para castigar.");
        }

        if (!string.Equals(categoriaUltimoCorte, "E", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                "El crédito debe encontrarse calificado en categoría E antes de ejecutar el castigo.");
        }

        var saldoReferencia = saldoUltimoCorte is { Centavos: > 0 } sCorte ? sCorte.Centavos : saldoCapital.Centavos;
        if (provisionConstituidaUltimoCorte is not { } prov ||
            prov.Centavos < saldoCapital.Centavos ||
            prov.Centavos < saldoReferencia)
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                "El crédito debe contar con una provisión constituida del 100 % de su saldo antes del castigo.");
        }

        if (diasMora < 0 || diasAlertaCastigo <= 0)
        {
            return Error.Funcional(CodigoErrorNoElegible, "Los días de mora deben ser no negativos y el umbral debe ser positivo.");
        }

        if (!porIncobrabilidad && diasMora < diasAlertaCastigo)
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                $"El crédito requiere al menos {diasAlertaCastigo} días de mora o declaración expresa de incobrabilidad para su castigo.");
        }

        if (!string.Equals(tipoOrganoResolucion, "DIRECTIVO", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorResolucionInvalida,
                "El castigo de cartera requiere una resolución válida del órgano directivo.");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Valida una recuperación parcial o total sobre un crédito castigado (ingreso <c>560405</c> y reverso de orden <c>710310/7203</c>).
    /// </summary>
    public static Resultado<Dinero> ValidarRecuperacion(
        string estadoCredito,
        Dinero montoRecuperado,
        Dinero saldoCastigadoPendiente)
    {
        if (!string.Equals(estadoCredito, "CASTIGADO", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-ESTADO",
                "Solo un crédito en estado CASTIGADO admite recuperación de cartera castigada.");
        }

        if (montoRecuperado.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-MONTO",
                "El monto recuperado debe ser mayor que cero.");
        }

        if (saldoCastigadoPendiente.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-SIN-SALDO",
                "El crédito castigado ya no mantiene saldo pendiente en cuentas de orden.");
        }

        if (montoRecuperado.Centavos > saldoCastigadoPendiente.Centavos)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-EXCEDE",
                "El monto recuperado supera el saldo pendiente del castigo en cuentas de orden.");
        }

        return Dinero.DeCentavos(checked(saldoCastigadoPendiente.Centavos - montoRecuperado.Centavos));
    }
}
