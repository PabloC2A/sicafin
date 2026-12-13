using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Contabilidad;

/// <summary>
/// Saldo congelado de una cuenta contable al cierre de un periodo (<c>con_saldo_contable</c>).
/// </summary>
public sealed class SaldoContable
{
    private SaldoContable(
        Guid cuentaContableId,
        Guid periodoContableId,
        Dinero saldoInicial,
        Dinero debitos,
        Dinero creditos,
        Dinero saldoFinal)
    {
        CuentaContableId = cuentaContableId;
        PeriodoContableId = periodoContableId;
        SaldoInicial = saldoInicial;
        Debitos = debitos;
        Creditos = creditos;
        SaldoFinal = saldoFinal;
    }

    /// <summary>Identificador de la cuenta contable.</summary>
    public Guid CuentaContableId { get; }

    /// <summary>Identificador del periodo contable al que corresponde el saldo.</summary>
    public Guid PeriodoContableId { get; }

    /// <summary>Saldo inicial del periodo.</summary>
    public Dinero SaldoInicial { get; }

    /// <summary>Suma de débitos aprobados del periodo.</summary>
    public Dinero Debitos { get; }

    /// <summary>Suma de créditos aprobados del periodo.</summary>
    public Dinero Creditos { get; }

    /// <summary>Saldo final congelado al cierre del periodo.</summary>
    public Dinero SaldoFinal { get; }

    /// <summary>
    /// Construye el saldo contable del periodo aplicando la naturaleza (<c>D</c> deudora o <c>A</c> acreedora).
    /// </summary>
    public static Resultado<SaldoContable> Crear(
        Guid cuentaContableId,
        Guid periodoContableId,
        Dinero saldoInicial,
        Dinero debitos,
        Dinero creditos,
        string naturaleza)
    {
        if (cuentaContableId == Guid.Empty || periodoContableId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La cuenta contable y el periodo contable son obligatorios.");
        }

        if (debitos.Centavos < 0 || creditos.Centavos < 0)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los débitos y créditos del periodo no pueden ser negativos.");
        }

        if (!Dinero.EsRangoValido(saldoInicial.Centavos) ||
            !Dinero.EsRangoValido(debitos.Centavos) ||
            !Dinero.EsRangoValido(creditos.Centavos))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El saldo contable excede el límite permitido.");
        }

        long saldoFinalCentavos;
        if (string.Equals(naturaleza, "D", StringComparison.Ordinal))
        {
            saldoFinalCentavos = checked(saldoInicial.Centavos + debitos.Centavos - creditos.Centavos);
        }
        else if (string.Equals(naturaleza, "A", StringComparison.Ordinal))
        {
            saldoFinalCentavos = checked(saldoInicial.Centavos + creditos.Centavos - debitos.Centavos);
        }
        else
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, $"La naturaleza contable '{naturaleza}' no es válida.");
        }

        if (!Dinero.EsRangoValido(saldoFinalCentavos))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El saldo contable excede el límite permitido.");
        }

        return new SaldoContable(
            cuentaContableId,
            periodoContableId,
            saldoInicial,
            debitos,
            creditos,
            Dinero.DeCentavos(saldoFinalCentavos));
    }

    /// <summary>Rehidrata un saldo contable congelado desde persistencia.</summary>
    public static Resultado<SaldoContable> Rehidratar(
        Guid cuentaContableId,
        Guid periodoContableId,
        Dinero saldoInicial,
        Dinero debitos,
        Dinero creditos,
        Dinero saldoFinal)
    {
        if (cuentaContableId == Guid.Empty || periodoContableId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La cuenta contable y el periodo contable son obligatorios.");
        }

        if (!Dinero.EsRangoValido(saldoInicial.Centavos) ||
            !Dinero.EsRangoValido(debitos.Centavos) ||
            !Dinero.EsRangoValido(creditos.Centavos) ||
            !Dinero.EsRangoValido(saldoFinal.Centavos) ||
            debitos.Centavos < 0 || creditos.Centavos < 0)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los montos del saldo contable rehidratado no son válidos.");
        }

        return new SaldoContable(cuentaContableId, periodoContableId, saldoInicial, debitos, creditos, saldoFinal);
    }
}
