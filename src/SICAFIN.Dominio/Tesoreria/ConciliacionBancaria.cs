using System.Globalization;
using SICAFIN.Dominio.Comun;



namespace SICAFIN.Dominio.Tesoreria;

/// <summary>
/// Conciliación bancaria mensual que contrasta el saldo del estado de cuenta contra el saldo en
/// libros y expone las partidas conciliatorias del período (<c>tes_conciliacion_bancaria</c>;
/// ).
/// </summary>
public sealed class ConciliacionBancaria
{
    public const long MontoMaximoCentavos = Dinero.MaximoCentavos;
    public const int LongitudMaximaPeriodo = 30;
    public const string CodigoErrorDatos = "E-TES-CONCILIACION-DATOS";
    public const string CodigoErrorPeriodo = "E-TES-CONCILIACION-PERIODO";
    public const string CodigoErrorSegregacion = "E-TES-CONCILIACION-SEGREGACION";

    private ConciliacionBancaria(
        Guid conciliacionId,
        Guid cuentaInstId,
        string periodo,
        Dinero saldoEstadoCuenta,
        Dinero saldoLibros,
        Dinero diferencia,
        Guid elaboradoPor,
        Guid? revisadoPor,
        IReadOnlyList<PartidaConciliatoria> partidas)
    {
        ConciliacionId = conciliacionId;
        CuentaInstId = cuentaInstId;
        Periodo = periodo;
        SaldoEstadoCuenta = saldoEstadoCuenta;
        SaldoLibros = saldoLibros;
        Diferencia = diferencia;
        ElaboradoPor = elaboradoPor;
        RevisadoPor = revisadoPor;
        Partidas = Array.AsReadOnly([.. partidas]);
    }

    /// <summary>Identificador único de la conciliación (<c>tes_conciliacion_bancaria.conciliacion_id</c>).</summary>
    public Guid ConciliacionId { get; }

    /// <summary>Cuenta institucional conciliada.</summary>
    public Guid CuentaInstId { get; }

    /// <summary>Período mensual conciliado en formato ISO <c>AAAA-MM</c>.</summary>
    public string Periodo { get; }

    /// <summary>Saldo reportado en el estado de cuenta bancario en centavos.</summary>
    public Dinero SaldoEstadoCuenta { get; }

    /// <summary>Saldo contable en libros al cierre del período en centavos.</summary>
    public Dinero SaldoLibros { get; }

    /// <summary>Diferencia exacta entre el estado de cuenta y libros (<c>SaldoEstadoCuenta - SaldoLibros</c>).</summary>
    public Dinero Diferencia { get; }

    /// <summary>Usuario contador que elabora la conciliación.</summary>
    public Guid ElaboradoPor { get; }

    /// <summary>Usuario distinto que revisa la conciliación cuando aplica.</summary>
    public Guid? RevisadoPor { get; }

    /// <summary>Partidas conciliatorias identificadas en el período.</summary>
    public IReadOnlyList<PartidaConciliatoria> Partidas { get; }

    /// <summary>Indica si el saldo del banco cuadra con libros sin partidas pendientes.</summary>
    public bool EstaCuadrada => Diferencia == Dinero.Cero && Partidas.Count == 0;

    /// <summary>Valida el formato mensual <c>AAAA-MM</c> y devuelve el rango de fechas del mes.</summary>
    public static Resultado<(string PeriodoNormalizado, DateOnly Desde, DateOnly Hasta)> ValidarPeriodo(string? periodo)
    {
        var limpio = periodo?.Trim() ?? string.Empty;
        if (limpio.Length != 7
            || limpio.Length > LongitudMaximaPeriodo
            || !DateOnly.TryParseExact(
                limpio + "-01",
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var primerDia))
        {
            return Error.Funcional(
                CodigoErrorPeriodo,
                "El período de conciliación debe tener formato mensual ISO AAAA-MM (por ejemplo 2026-11).");
        }

        var ultimoDia = new DateOnly(primerDia.Year, primerDia.Month, DateTime.DaysInMonth(primerDia.Year, primerDia.Month));
        return (limpio, primerDia, ultimoDia);
    }

    /// <summary>Crea una conciliación bancaria validando período, saldos, segregación y límites.</summary>
    public static Resultado<ConciliacionBancaria> Crear(
        Guid cuentaInstId,
        string periodo,
        Dinero saldoEstadoCuenta,
        Dinero saldoLibros,
        Guid elaboradoPor,
        IReadOnlyList<PartidaConciliatoria>? partidas = null,
        Guid? revisadoPor = null,
        Guid? conciliacionId = null)
    {
        if (cuentaInstId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La cuenta institucional a conciliar es obligatoria.");
        }

        if (conciliacionId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la conciliación no es válido.");
        }

        if (elaboradoPor == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El usuario que elabora la conciliación es obligatorio.");
        }

        if (revisadoPor == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del revisor no es válido.");
        }

        if (revisadoPor.HasValue && revisadoPor.Value == elaboradoPor)
        {
            return Error.Funcional(
                CodigoErrorSegregacion,
                "Quien revisa la conciliación bancaria debe ser un usuario distinto de quien la elaboró.");
        }

        var periodoRes = ValidarPeriodo(periodo);
        if (periodoRes.EsFallo)
        {
            return periodoRes.Error;
        }

        if (saldoEstadoCuenta.Centavos < 0 || saldoEstadoCuenta.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El saldo del estado de cuenta debe ser no negativo y no superar el límite permitido.");
        }

        if (saldoLibros.Centavos < 0 || saldoLibros.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El saldo en libros debe ser no negativo y no superar el límite permitido.");
        }

        var diferencia = saldoEstadoCuenta - saldoLibros;
        if (Math.Abs(diferencia.Centavos) > MontoMaximoCentavos)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La diferencia de conciliación supera el rango máximo permitido.");
        }

        return new ConciliacionBancaria(
            conciliacionId ?? Guid.CreateVersion7(),
            cuentaInstId,
            periodoRes.Valor.PeriodoNormalizado,
            saldoEstadoCuenta,
            saldoLibros,
            diferencia,
            elaboradoPor,
            revisadoPor,
            partidas ?? []);
    }

    /// <summary>Reconstruye una conciliación bancaria desde almacenamiento confiable.</summary>
    public static ConciliacionBancaria Reconstruir(
        Guid conciliacionId,
        Guid cuentaInstId,
        string periodo,
        Dinero saldoEstadoCuenta,
        Dinero saldoLibros,
        Dinero diferencia,
        Guid elaboradoPor,
        Guid? revisadoPor,
        IReadOnlyList<PartidaConciliatoria>? partidas = null) =>
        new(
            conciliacionId,
            cuentaInstId,
            periodo,
            saldoEstadoCuenta,
            saldoLibros,
            diferencia,
            elaboradoPor,
            revisadoPor,
            partidas ?? []);
}
