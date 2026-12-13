using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Ahorro;

/// <summary>
/// Foto congelada de una cuenta de ahorro al cierre de un periodo contable (<c>aho_corte_cuenta_ahorro</c>).
/// </summary>
public sealed class CorteCuentaAhorro
{
    private const long LimiteCentavos = Dinero.MaximoCentavos;
    private const long LimiteTasaMillonesimas = Tasa.MaximoMillonesimas;

    private CorteCuentaAhorro(
        Guid cuentaAhorroId,
        DateOnly fechaCorte,
        Guid periodoContableId,
        Dinero saldoInicial,
        Dinero valorIngresos,
        Dinero valorEgresos,
        int numeroIngresos,
        int numeroEgresos,
        Dinero saldoFinal,
        Dinero interesPorPagar,
        long tasaVigenteMillonesimas,
        DateOnly fechaUltimaTransaccion,
        string estadoOperacion,
        string estadoCuenta)
    {
        CuentaAhorroId = cuentaAhorroId;
        FechaCorte = fechaCorte;
        PeriodoContableId = periodoContableId;
        SaldoInicial = saldoInicial;
        ValorIngresos = valorIngresos;
        ValorEgresos = valorEgresos;
        NumeroIngresos = numeroIngresos;
        NumeroEgresos = numeroEgresos;
        SaldoFinal = saldoFinal;
        InteresPorPagar = interesPorPagar;
        TasaVigenteMillonesimas = tasaVigenteMillonesimas;
        FechaUltimaTransaccion = fechaUltimaTransaccion;
        EstadoOperacion = estadoOperacion;
        EstadoCuenta = estadoCuenta;
    }

    /// <summary>Identificador de la cuenta de ahorro.</summary>
    public Guid CuentaAhorroId { get; }

    /// <summary>Fecha de corte del periodo cerrado.</summary>
    public DateOnly FechaCorte { get; }

    /// <summary>Identificador del periodo contable cerrado.</summary>
    public Guid PeriodoContableId { get; }

    /// <summary>Saldo inicial de la cuenta al inicio del periodo.</summary>
    public Dinero SaldoInicial { get; }

    /// <summary>Total de ingresos (créditos) registrados durante el periodo.</summary>
    public Dinero ValorIngresos { get; }

    /// <summary>Total de egresos (débitos) registrados durante el periodo.</summary>
    public Dinero ValorEgresos { get; }

    /// <summary>Cantidad de movimientos de ingreso del periodo.</summary>
    public int NumeroIngresos { get; }

    /// <summary>Cantidad de movimientos de egreso del periodo.</summary>
    public int NumeroEgresos { get; }

    /// <summary>Saldo final congelado (<c>saldo_inicial + valor_ingresos - valor_egresos</c>).</summary>
    public Dinero SaldoFinal { get; }

    /// <summary>Interés devengado pendiente de pago al corte.</summary>
    public Dinero InteresPorPagar { get; }

    /// <summary>Tasa nominal anual vigente expresada en millonésimas.</summary>
    public long TasaVigenteMillonesimas { get; }

    /// <summary>Fecha de la última transacción o apertura de la cuenta.</summary>
    public DateOnly FechaUltimaTransaccion { get; }

    /// <summary>Estado operativo SEPS (<c>VG</c> vigente o <c>NV</c> no vigente).</summary>
    public string EstadoOperacion { get; }

    /// <summary>Estado de la cuenta de ahorro al corte.</summary>
    public string EstadoCuenta { get; }

    /// <summary>Crea una foto congelada validando la ecuación de saldo y restricciones normativas.</summary>
    public static Resultado<CorteCuentaAhorro> Crear(
        Guid cuentaAhorroId,
        DateOnly fechaCorte,
        Guid periodoContableId,
        Dinero saldoInicial,
        Dinero valorIngresos,
        Dinero valorEgresos,
        int numeroIngresos,
        int numeroEgresos,
        Dinero interesPorPagar,
        long tasaVigenteMillonesimas,
        DateOnly fechaUltimaTransaccion,
        string estadoOperacion,
        string estadoCuenta)
    {
        if (cuentaAhorroId == Guid.Empty || periodoContableId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La cuenta de ahorro y el periodo contable son obligatorios.");
        }

        if (fechaCorte == default || fechaUltimaTransaccion == default)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Las fechas del corte de cuenta de ahorro son obligatorias.");
        }

        if (fechaUltimaTransaccion > fechaCorte)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La fecha de última transacción no puede ser posterior a la fecha de corte.");
        }

        if (valorIngresos.Centavos < 0 || valorEgresos.Centavos < 0 || interesPorPagar.Centavos < 0)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los ingresos, egresos e interés por pagar no pueden ser negativos.");
        }

        if (numeroIngresos < 0 || numeroEgresos < 0)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los contadores de movimientos no pueden ser negativos.");
        }

        if ((valorIngresos.Centavos > 0 && numeroIngresos == 0) ||
            (valorEgresos.Centavos > 0 && numeroEgresos == 0))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los montos de ingresos o egresos requieren al menos un movimiento registrado.");
        }

        if (tasaVigenteMillonesimas is < 0 or > LimiteTasaMillonesimas)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La tasa vigente excede el límite permitido.");
        }

        if (!string.Equals(estadoOperacion, "VG", StringComparison.Ordinal) &&
            !string.Equals(estadoOperacion, "NV", StringComparison.Ordinal))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, $"El estado de operación '{estadoOperacion}' debe ser VG o NV.");
        }

        if (string.IsNullOrWhiteSpace(estadoCuenta) || estadoCuenta.Trim().Length > 30)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El estado de la cuenta de ahorro es obligatorio y no debe superar 30 caracteres.");
        }

        if (saldoInicial.Centavos is < 0 or > LimiteCentavos ||
            valorIngresos.Centavos > LimiteCentavos || valorEgresos.Centavos > LimiteCentavos ||
            interesPorPagar.Centavos > LimiteCentavos)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los montos del corte de cuenta de ahorro no son válidos.");
        }

        var saldoFinalCentavos = saldoInicial.Centavos + valorIngresos.Centavos - valorEgresos.Centavos;
        if (saldoFinalCentavos is < 0 or > LimiteCentavos)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los montos del corte de cuenta de ahorro exceden el límite permitido.");
        }

        return new CorteCuentaAhorro(
            cuentaAhorroId,
            fechaCorte,
            periodoContableId,
            saldoInicial,
            valorIngresos,
            valorEgresos,
            numeroIngresos,
            numeroEgresos,
            Dinero.DeCentavos(saldoFinalCentavos),
            interesPorPagar,
            tasaVigenteMillonesimas,
            fechaUltimaTransaccion,
            estadoOperacion,
            estadoCuenta.Trim());
    }
}
