using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.TesoreriaEInversiones;

/// <summary>
/// Movimiento del extracto bancario asociado a una cuenta institucional (<c>tes_movimiento_bancario</c>;
/// <c>SCRUM-98</c> / <c>CU-D9.1</c>).
/// </summary>
public sealed class MovimientoBancario
{
    public const string TipoTransferenciaEntrante = "TRANSFERENCIA_ENTRANTE";
    public const string TipoTransferenciaSaliente = "TRANSFERENCIA_SALIENTE";
    public const string TipoDeposito = "DEPOSITO";
    public const string TipoRetiro = "RETIRO";
    public const string TipoNotaDebito = "NOTA_DEBITO";
    public const string TipoNotaCredito = "NOTA_CREDITO";
    public const long MontoMaximoCentavos = Dinero.MaximoCentavos;
    public const int LongitudMaximaReferencia = 200;
    public const string CodigoErrorDatos = "E-TES-MOVIMIENTO-DATOS";

    private MovimientoBancario(
        Guid movBancoId,
        string tipo,
        Guid cuentaInstId,
        Guid? transaccionId,
        DateOnly fecha,
        Dinero valor,
        string? referencia)
    {
        MovBancoId = movBancoId;
        Tipo = tipo;
        CuentaInstId = cuentaInstId;
        TransaccionId = transaccionId;
        Fecha = fecha;
        Valor = valor;
        Referencia = referencia;
    }

    /// <summary>Identificador único del movimiento bancario (<c>tes_movimiento_bancario.mov_banco_id</c>).</summary>
    public Guid MovBancoId { get; }

    /// <summary>Tipo de movimiento admitido por el extracto bancario.</summary>
    public string Tipo { get; }

    /// <summary>Cuenta institucional sobre la que impacta el movimiento.</summary>
    public Guid CuentaInstId { get; }

    /// <summary>Transacción de tesorería vinculada cuando el movimiento ya fue registrado en caja.</summary>
    public Guid? TransaccionId { get; }

    /// <summary>Fecha del movimiento en el estado de cuenta bancario.</summary>
    public DateOnly Fecha { get; }

    /// <summary>Monto exacto del movimiento en centavos no negativos.</summary>
    public Dinero Valor { get; }

    /// <summary>Número de referencia o detalle de la transferencia o nota bancaria.</summary>
    public string? Referencia { get; }

    /// <summary>Indica si el movimiento incrementa el saldo de la cuenta bancaria.</summary>
    public bool EsIngreso => Tipo is TipoTransferenciaEntrante or TipoDeposito or TipoNotaCredito;

    /// <summary>Valor con signo contable desde la perspectiva de la cuenta de ahorro institucional.</summary>
    public Dinero ValorConSigno => EsIngreso ? Valor : -Valor;

    /// <summary>Crea un movimiento bancario inmutable validando tipo, fecha, valor y referencia.</summary>
    public static Resultado<MovimientoBancario> Crear(
        Guid cuentaInstId,
        string tipo,
        DateOnly fecha,
        Dinero valor,
        string? referencia = null,
        Guid? transaccionId = null,
        Guid? movBancoId = null)
    {
        if (cuentaInstId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La cuenta institucional del movimiento es obligatoria.");
        }

        if (movBancoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del movimiento bancario no es válido.");
        }

        if (transaccionId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la transacción vinculada no es válido.");
        }

        var tipoRes = NormalizarTipo(tipo);
        if (tipoRes.EsFallo)
        {
            return tipoRes.Error;
        }

        if (fecha == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha del movimiento bancario es obligatoria.");
        }

        if (valor.Centavos < 0 || valor.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El valor del movimiento bancario debe estar entre 0 y el límite máximo permitido.");
        }

        var referenciaLimpia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        if (referenciaLimpia is not null && referenciaLimpia.Length > LongitudMaximaReferencia)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                $"La referencia del movimiento bancario no puede superar {LongitudMaximaReferencia} caracteres.");
        }

        return new MovimientoBancario(
            movBancoId ?? Guid.CreateVersion7(),
            tipoRes.Valor,
            cuentaInstId,
            transaccionId,
            fecha,
            valor,
            referenciaLimpia);
    }

    /// <summary>Reconstruye un movimiento bancario desde almacenamiento confiable.</summary>
    public static MovimientoBancario Reconstruir(
        Guid movBancoId,
        string tipo,
        Guid cuentaInstId,
        Guid? transaccionId,
        DateOnly fecha,
        Dinero valor,
        string? referencia) =>
        new(movBancoId, tipo, cuentaInstId, transaccionId, fecha, valor, referencia);

    private static Resultado<string> NormalizarTipo(string? tipo) =>
        (tipo?.Trim().ToUpperInvariant()) switch
        {
            TipoTransferenciaEntrante => TipoTransferenciaEntrante,
            TipoTransferenciaSaliente => TipoTransferenciaSaliente,
            TipoDeposito => TipoDeposito,
            TipoRetiro => TipoRetiro,
            TipoNotaDebito => TipoNotaDebito,
            TipoNotaCredito => TipoNotaCredito,
            _ => Error.Funcional(
                CodigoErrorDatos,
                "El tipo de movimiento bancario debe ser TRANSFERENCIA_ENTRANTE, TRANSFERENCIA_SALIENTE, DEPOSITO, RETIRO, NOTA_DEBITO o NOTA_CREDITO."),
        };
}
