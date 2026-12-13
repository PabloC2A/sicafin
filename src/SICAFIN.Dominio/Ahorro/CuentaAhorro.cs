using System.Globalization;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;

namespace SICAFIN.Dominio.Ahorro;

/// <summary>Estados válidos de la cuenta de ahorro (<c>aho_cuenta_ahorro.estado</c>).</summary>
public enum EstadoCuentaAhorro
{
    /// <summary>Cuenta operativa habilitada para depósitos y retiros.</summary>
    Activa,

    /// <summary>Cuenta sin movimientos durante el período de inactividad normativo; se reactiva con un movimiento.</summary>
    Inactiva,

    /// <summary>Cuenta con restricción operativa vigente.</summary>
    Bloqueada,

    /// <summary>Cuenta cerrada definitivamente; no admite nuevos movimientos (<c>E-AHO-007</c>).</summary>
    Cancelada,
}

/// <summary>
/// Raíz de agregado <c>CuentaAhorro</c> (<c>aho_cuenta_ahorro</c>,
/// <c>aho_movimiento_ahorro</c>).
/// </summary>
public sealed class CuentaAhorro
{
    /// <summary>Código canónico del tipo de cuenta a la vista en V1 (<c>aho_cuenta_ahorro.tipo_cuenta</c>).</summary>
    public const string CodigoTipoCuentaVista = "V";

    /// <summary>Código canónico del tipo de depósito a la vista en V1 (<c>aho_cuenta_ahorro.tipo_deposito</c>).</summary>
    public const string CodigoTipoDepositoALaVista = "DA";

    /// <summary>Longitud máxima de <c>aho_cuenta_ahorro.numero_cuenta</c>.</summary>
    public const int LongitudMaximaNumeroCuenta = 32;

    /// <summary>Monto máximo permitido por las restricciones <c>CHECK</c> de SQLite en centavos.</summary>
    public const long MontoMaximoCentavos = Dinero.MaximoCentavos;

    private readonly List<MovimientoAhorro> _movimientos = [];

    private CuentaAhorro(
        Guid cuentaAhorroId,
        Guid socioId,
        string numeroCuenta,
        string tipoCuenta,
        string tipoDeposito,
        DateOnly fechaApertura,
        Dinero saldoContable,
        Dinero saldoBloqueado,
        Dinero interesAcumulado,
        Dinero saldoPromedioMes,
        DateOnly? fechaUltimoMovimiento,
        EstadoCuentaAhorro estado,
        DateOnly? fechaCierre,
        string? causalCierre,
        Guid? productoId,
        Guid? versionProductoId,
        int ultimaSecuenciaMovimiento)
    {
        CuentaAhorroId = cuentaAhorroId;
        SocioId = socioId;
        NumeroCuenta = numeroCuenta;
        TipoCuenta = tipoCuenta;
        TipoDeposito = tipoDeposito;
        FechaApertura = fechaApertura;
        SaldoContable = saldoContable;
        SaldoBloqueado = saldoBloqueado;
        InteresAcumulado = interesAcumulado;
        SaldoPromedioMes = saldoPromedioMes;
        FechaUltimoMovimiento = fechaUltimoMovimiento;
        Estado = estado;
        FechaCierre = fechaCierre;
        CausalCierre = causalCierre;
        Contrato = (productoId, versionProductoId) switch
        {
            (Guid producto, Guid version) => new ContratoAhorro(cuentaAhorroId, producto, version, fechaApertura),
            (null, null) => null,
            _ => throw new ArgumentException("La vinculación contractual está incompleta.")
        };
        UltimaSecuenciaMovimiento = ultimaSecuenciaMovimiento;
    }

    /// <summary>Identificador único de la cuenta (<c>aho_cuenta_ahorro.cuenta_ahorro_id</c>).</summary>
    public Guid CuentaAhorroId { get; }

    /// <summary>Identificador único del socio titular (una cuenta por socio).</summary>
    public Guid SocioId { get; }

    /// <summary>Número correlativo único de la cuenta (<c>AHO-000001</c>).</summary>
    public string NumeroCuenta { get; }

    /// <summary>Tipo de cuenta (<c>V</c> para ahorro a la vista).</summary>
    public string TipoCuenta { get; }

    /// <summary>Tipo de depósito (<c>DA</c> para depósito a la vista).</summary>
    public string TipoDeposito { get; }

    /// <summary>Fecha operativa de apertura de la cuenta.</summary>
    public DateOnly FechaApertura { get; }

    /// <summary>Saldo contable total en centavos (<c>long</c>).</summary>
    public Dinero SaldoContable { get; private set; }

    /// <summary>Saldo bloqueado en centavos (<c>long</c>).</summary>
    public Dinero SaldoBloqueado { get; private set; }

    /// <summary>Saldo disponible calculado como contable menos bloqueado.</summary>
    public Dinero SaldoDisponible => SaldoContable - SaldoBloqueado;

    /// <summary>Interés acumulado pendiente de capitalizar en centavos.</summary>
    public Dinero InteresAcumulado { get; private set; }

    /// <summary>Saldo promedio del mes en centavos.</summary>
    public Dinero SaldoPromedioMes { get; private set; }

    /// <summary>Fecha operativa del último movimiento registrado.</summary>
    public DateOnly? FechaUltimoMovimiento { get; private set; }

    /// <summary>Estado operativo vigente de la cuenta de ahorro.</summary>
    public EstadoCuentaAhorro Estado { get; private set; }

    /// <summary>Fecha de cierre definitivo cuando está cancelada.</summary>
    public DateOnly? FechaCierre { get; private set; }

    /// <summary>Causal de cierre cuando está cancelada.</summary>
    public string? CausalCierre { get; private set; }

    /// <summary>Las proyecciones sin contrato no pueden ordenar movimientos.</summary>
    public ContratoAhorro? Contrato { get; }
    public Guid? ProductoId => Contrato?.ProductoId;

    /// <summary>Secuencia del último movimiento registrado en la cuenta.</summary>
    public int UltimaSecuenciaMovimiento { get; private set; }

    /// <summary>Movimientos de ahorro pendientes o cargados en el agregado (<c>aho_movimiento_ahorro</c>).</summary>
    public IReadOnlyList<MovimientoAhorro> Movimientos => _movimientos.AsReadOnly();

    /// <summary>Formatea el número correlativo determinista de la cuenta (<c>AHO-000001</c>).</summary>
    public static Resultado<string> FormatearNumeroCuenta(long correlativo) =>
        correlativo < 1
            ? Error.Funcional("E-AHO-NUMERO-CUENTA", "El correlativo del número de cuenta debe ser mayor o igual a uno.")
            : string.Create(CultureInfo.InvariantCulture, $"AHO-{correlativo:D6}");

    /// <summary>
    /// Valida el monto mínimo de apertura exigido por la caja frente al depósito inicial declarado
    /// . Cero significa que no se exige depósito inicial.
    /// </summary>
    public static Resultado ValidarMontoMinimoApertura(Dinero montoMinimoApertura, Dinero? depositoInicial)
    {
        if (montoMinimoApertura.Centavos < 0 || montoMinimoApertura.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-APERTURA",
                "El monto mínimo de apertura configurado no puede ser negativo.");
        }

        if (depositoInicial is { } dep && (dep.Centavos < 0 || dep.Centavos > MontoMaximoCentavos))
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto del depósito inicial no puede ser negativo ni superar el máximo permitido.");
        }

        var depositoEfectivo = depositoInicial ?? Dinero.Cero;
        if (montoMinimoApertura.Centavos > 0 && depositoEfectivo.Centavos == 0)
        {
            return Error.Funcional(
                "E-AHO-MONTO-MINIMO-APERTURA",
                $"La caja exige un monto mínimo de apertura de USD {montoMinimoApertura}; registre el depósito inicial en ventanilla.");
        }

        if (depositoEfectivo.Centavos > 0 && depositoEfectivo < montoMinimoApertura)
        {
            return Error.Funcional(
                "E-AHO-MONTO-MINIMO-APERTURA",
                $"El depósito inicial de USD {depositoEfectivo} es inferior al monto mínimo de apertura vigente (USD {montoMinimoApertura}).");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Abre una nueva cuenta de ahorro a la vista en estado <c>ACTIVA</c> con saldo inicial cero
    /// . Si la operación incluye depósito inicial en la misma
    /// unidad de trabajo, invocar a continuación <see cref="Depositar"/>.
    /// </summary>
    public static Resultado<CuentaAhorro> Abrir(
        Guid cuentaAhorroId,
        Socio socio,
        ProductoFinanciero producto,
        CondicionesAhorro condiciones,
        string numeroCuenta,
        DateOnly fechaApertura,
        Dinero? depositoInicialPrevisto = null,
        Dinero? montoMinimoAperturaEfectivo = null)
    {
        if (cuentaAhorroId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-CUENTA-ID", "El identificador de la cuenta de ahorro es obligatorio.");
        }

        if (socio is null)
        {
            return Error.Funcional("E-PER-SOCIO-NO-ENCONTRADO", "El socio indicado no existe en el registro institucional.");
        }

        if (socio.Estado != EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ACTIVO",
                "Solo un socio en estado ACTIVO puede abrir una cuenta de ahorro.");
        }

        if (fechaApertura == default)
        {
            return Error.Funcional("E-AHO-FECHA-APERTURA", "La fecha operativa de apertura de la cuenta es obligatoria.");
        }

        if (producto is null
            || producto.Tipo != TipoProductoFinanciero.Ahorro
            || producto.Estado != EstadoProductoFinanciero.Activo
            || producto.VigenteDesde > fechaApertura
            || (producto.VigenteHasta is { } hasta && hasta < fechaApertura))
        {
            return Error.Funcional(
                "E-AHO-PRODUCTO-NO-VIGENTE",
                "No existe un producto de ahorro a la vista activo vigente para abrir la cuenta.");
        }

        if (condiciones is null || condiciones.ProductoId != producto.ProductoId || !condiciones.Activo)
        {
            return Error.Funcional(
                "E-AHO-CONDICIONES-NO-VIGENTE",
                "El producto de ahorro vigente no posee una versión contratable.");
        }

        var numeroLimpio = numeroCuenta?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(numeroLimpio) || numeroLimpio.Length > LongitudMaximaNumeroCuenta)
        {
            return Error.Funcional(
                "E-AHO-NUMERO-CUENTA",
                "El número de cuenta es obligatorio y no debe superar 32 caracteres.");
        }

        var montoMinimo = montoMinimoAperturaEfectivo ?? producto.MontoMinimoApertura;
        var validacionMinimo = ValidarMontoMinimoApertura(montoMinimo, depositoInicialPrevisto);
        if (validacionMinimo.EsFallo)
        {
            return validacionMinimo.Error;
        }

        var cuenta = new CuentaAhorro(
            cuentaAhorroId,
            socio.SocioId,
            numeroLimpio,
            CodigoTipoCuentaVista,
            CodigoTipoDepositoALaVista,
            fechaApertura,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            fechaUltimoMovimiento: null,
            EstadoCuentaAhorro.Activa,
            fechaCierre: null,
            causalCierre: null,
            producto.ProductoId,
            condiciones.VersionProductoId,
            ultimaSecuenciaMovimiento: 0);

        return cuenta;
    }

    /// <summary>
    /// Valida que la naturaleza de un movimiento en Depositar ahorro sea estrictamente
    /// de crédito (<c>'C'</c>), rechazando cualquier intento de débito o retiro.
    /// </summary>
    public static Resultado ValidarNaturalezaDeposito(string? naturaleza) =>
        string.Equals(naturaleza?.Trim(), "C", StringComparison.OrdinalIgnoreCase)
            ? Resultado.Exito()
            : Error.Funcional(
                "E-AHO-NATURALEZA-INVALIDA",
                "El depósito de ahorro admite únicamente movimientos de crédito ('C'); para retiros o débitos utilice el flujo de retiros.");

    /// <summary>
    /// Acredita un depósito en la cuenta (<c>naturaleza = 'C'</c>), actualizando saldo contable,
    /// saldo contable y secuencia de movimientos.
    /// </summary>
    public Resultado<MovimientoAhorro> Depositar(
        Guid movimientoId,
        Guid transaccionId,
        Guid versionProductoId,
        Dinero monto,
        DateOnly fechaValor) =>
        AcreditarInterno(
            movimientoId,
            transaccionId,
            versionProductoId,
            monto,
            fechaValor,
            reactivarYActualizarActividad: true);

    private Resultado<MovimientoAhorro> AcreditarInterno(
        Guid movimientoId,
        Guid transaccionId,
        Guid versionProductoId,
        Dinero monto,
        DateOnly fechaValor,
        bool reactivarYActualizarActividad)
    {
        if (movimientoId == Guid.Empty || transaccionId == Guid.Empty || versionProductoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-AHO-IDENTIFICADOR",
                "El depósito requiere identificadores válidos de movimiento, transacción y condiciones.");
        }

        if (monto.Centavos <= 0 || monto.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto del depósito debe ser mayor que cero.");
        }

        if (fechaValor == default || fechaValor < FechaApertura)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "La fecha valor del depósito es obligatoria.");
        }

        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite movimientos. Seleccione una cuenta activa.");
        }

        if (Contrato?.VersionProductoId != versionProductoId)
        {
            return Error.Funcional("E-AHO-CONTRATO", "El movimiento no corresponde a la versión contratada.");
        }

        long nuevoSaldoContableCentavos;
        try
        {
            nuevoSaldoContableCentavos = checked(SaldoContable.Centavos + monto.Centavos);
        }
        catch (OverflowException)
        {
            return Error.Funcional("E-AHO-MONTO-INVALIDO", "El saldo resultante supera el máximo permitido.");
        }

        if (nuevoSaldoContableCentavos > MontoMaximoCentavos)
        {
            return Error.Funcional("E-AHO-MONTO-INVALIDO", "El saldo resultante supera el máximo permitido.");
        }

        if (UltimaSecuenciaMovimiento == int.MaxValue)
        {
            return Error.Funcional("E-AHO-SECUENCIA-LIMITE", "La cuenta alcanzó el máximo de movimientos secuenciales.");
        }

        var saldoFinal = Dinero.DeCentavos(nuevoSaldoContableCentavos);
        var secuencia = checked(UltimaSecuenciaMovimiento + 1);
        var movimiento = new MovimientoAhorro(
            movimientoId,
            transaccionId,
            CuentaAhorroId,
            versionProductoId,
            "C",
            monto,
            saldoFinal,
            fechaValor,
            secuencia);

        SaldoContable = saldoFinal;
        UltimaSecuenciaMovimiento = secuencia;
        if (reactivarYActualizarActividad)
        {
            FechaUltimoMovimiento = fechaValor;
            if (Estado == EstadoCuentaAhorro.Inactiva)
            {
                Estado = EstadoCuentaAhorro.Activa;
            }
        }

        _movimientos.Add(movimiento);
        return movimiento;
    }

    /// <summary>
    /// Valida que la naturaleza de un movimiento en Retirar ahorro sea estrictamente
    /// de débito (<c>'D'</c>).
    /// </summary>
    public static Resultado ValidarNaturalezaRetiro(string? naturaleza) =>
        string.Equals(naturaleza?.Trim(), "D", StringComparison.OrdinalIgnoreCase)
            ? Resultado.Exito()
            : Error.Funcional(
                "E-AHO-NATURALEZA-INVALIDA",
                "El retiro de ahorro admite únicamente movimientos de débito ('D'); para depósitos utilice el flujo de depósitos.");

    /// <summary>
    /// Calcula el monto máximo retirable descontando <c>aho_version_producto.saldo_minimo</c>
    /// sobre <c>v_aho_saldo_disponible.saldo_disponible</c>.
    /// </summary>
    public static Dinero CalcularMontoMaximoRetirable(Dinero saldoDisponibleVista, Dinero saldoMinimoContrato)
    {
        var saldoMinimo = saldoMinimoContrato.Centavos < 0 ? 0L : saldoMinimoContrato.Centavos;
        var disponibleNeto = saldoDisponibleVista.Centavos - saldoMinimo;
        return Dinero.DeCentavos(disponibleNeto > 0L ? disponibleNeto : 0L);
    }

    /// <summary>
    /// Debita un retiro de ahorro (<c>naturaleza = 'D'</c>), validando cuenta no cancelada ni bloqueada,
    /// contrato que permite retiros y monto dentro del máximo retirable (<c>v_aho_saldo_disponible − saldo_minimo</c>;
    /// <c>R-02</c>).
    /// </summary>
    public Resultado<MovimientoAhorro> Retirar(
        Guid movimientoId,
        Guid transaccionId,
        Guid versionProductoId,
        Dinero monto,
        DateOnly fechaValor,
        Dinero saldoDisponibleVista,
        Dinero saldoMinimoContrato,
        bool permiteRetiros = true)
    {
        if (movimientoId == Guid.Empty || transaccionId == Guid.Empty || versionProductoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-AHO-IDENTIFICADOR",
                "El retiro requiere identificadores válidos de movimiento, transacción y condiciones.");
        }

        if (monto.Centavos <= 0 || monto.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto del retiro debe ser mayor que cero.");
        }

        if (fechaValor == default || fechaValor < FechaApertura)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "La fecha valor del retiro es obligatoria.");
        }

        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite movimientos. Seleccione una cuenta activa.");
        }

        if (Estado == EstadoCuentaAhorro.Bloqueada)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-BLOQUEADA",
                "La cuenta está inmovilizada o bloqueada y no admite retiros.");
        }

        if (!permiteRetiros)
        {
            return Error.Funcional(
                "E-AHO-CONDICIONES-NO-RETIRABLE",
                "El contrato de ahorro no admite retiros a la vista.");
        }

        var montoMaximoRetirable = CalcularMontoMaximoRetirable(
            saldoDisponibleVista < SaldoDisponible ? saldoDisponibleVista : SaldoDisponible, saldoMinimoContrato);
        if (monto.Centavos > montoMaximoRetirable.Centavos)
        {
            return Error.Funcional(
                "E-AHO-SALDO-INSUFICIENTE",
                $"El monto solicitado (USD {monto}) supera el monto máximo retirable de la cuenta (USD {montoMaximoRetirable}).");
        }

        return DebitarInterno(movimientoId, transaccionId, versionProductoId, monto, fechaValor, reactivar: true);
    }

    /// <summary>
    /// Capitaliza intereses devengados en la cuenta acreditando el saldo contable
    /// y dejando <see cref="InteresAcumulado"/> en cero. No reactiva cuentas en estado <c>INACTIVA</c>
    /// ni altera la fecha del último movimiento del socio cuando la cuenta está inactiva.
    /// </summary>
    public Resultado<MovimientoAhorro> CapitalizarInteres(
        Guid movimientoId,
        Guid transaccionId,
        Guid versionProductoId,
        Dinero interesCapitalizado,
        DateOnly fechaValor)
    {
        var movRes = AcreditarInterno(
            movimientoId,
            transaccionId,
            versionProductoId,
            interesCapitalizado,
            fechaValor,
            reactivarYActualizarActividad: Estado != EstadoCuentaAhorro.Inactiva);
        if (movRes.EsFallo)
        {
            return movRes.Error;
        }

        InteresAcumulado = Dinero.Cero;
        return movRes.Valor;
    }

    /// <summary>Compensa deudas con una transacción contable independiente del pago.</summary>
    public Resultado<MovimientoAhorro> AplicarCompensacionLiquidacion(
        Guid movimientoId, Guid transaccionId, Guid versionProductoId, Dinero montoCompensado, DateOnly fechaValor) =>
        DebitarPorLiquidacion(movimientoId, transaccionId, versionProductoId, montoCompensado, fechaValor);

    /// <summary>
    /// Debita el valor neto o total de cierre en una liquidación de haberes,
    /// permitiendo llevar el saldo contable hasta cero sin restringirlo por <c>saldo_minimo</c>.
    /// </summary>
    public Resultado<MovimientoAhorro> DebitarPorLiquidacion(
        Guid movimientoId,
        Guid transaccionId,
        Guid versionProductoId,
        Dinero monto,
        DateOnly fechaValor)
    {
        if (movimientoId == Guid.Empty || transaccionId == Guid.Empty || versionProductoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-AHO-IDENTIFICADOR",
                "El débito por liquidación requiere identificadores válidos de movimiento, transacción y condiciones.");
        }

        if (monto.Centavos <= 0 || monto.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto a debitar por liquidación debe ser mayor que cero.");
        }

        if (fechaValor == default || fechaValor < FechaApertura)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "La fecha valor del débito por liquidación es obligatoria.");
        }

        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite movimientos.");
        }

        if (Estado == EstadoCuentaAhorro.Bloqueada)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-BLOQUEADA-JUDICIAL",
                "Una cuenta BLOQUEADA por orden judicial no se cancela hasta que se levante la orden.");
        }

        return DebitarInterno(movimientoId, transaccionId, versionProductoId, monto, fechaValor);
    }

    /// <summary>
    /// Marca la cuenta como <c>INACTIVA</c> cuando está <c>ACTIVA</c> y supera el plazo vigente sin movimientos.
    /// </summary>
    public Resultado Inactivar(DateOnly fechaCorte, int mesesInactividad)
    {
        if (fechaCorte == default || fechaCorte < FechaApertura)
        {
            return Error.Funcional(
                "E-AHO-FECHA-INVALIDA",
                "La fecha de corte para evaluar inactividad es obligatoria y no puede preceder a la apertura.");
        }

        if (mesesInactividad <= 0 || mesesInactividad > (fechaCorte.Year - 1) * 12 + fechaCorte.Month - 1)
        {
            return Error.Funcional(
                "E-AHO-INACTIVIDAD-PLAZO",
                "El plazo de inactividad vigente debe ser mayor que cero meses.");
        }

        if (Estado != EstadoCuentaAhorro.Activa)
        {
            return Error.Funcional(
                "E-AHO-ESTADO",
                "Solo una cuenta en estado ACTIVA puede pasar a estado INACTIVA.");
        }

        var fechaReferencia = FechaUltimoMovimiento ?? FechaApertura;
        var fechaLimite = fechaCorte.AddMonths(-mesesInactividad);
        if (fechaReferencia > fechaLimite)
        {
            return Error.Funcional(
                "E-AHO-INACTIVIDAD-NO-CUMPLIDA",
                "La cuenta registra actividad reciente dentro del plazo de inactividad vigente.");
        }

        Estado = EstadoCuentaAhorro.Inactiva;
        return Resultado.Exito();
    }

    /// <summary>
    /// Cierra definitivamente la cuenta de ahorro pasándola a estado <c>CANCELADA</c> con la causal
    /// de salida. Exige saldo contable, saldo bloqueado e interés acumulado en cero.
    /// </summary>
    public Resultado Cerrar(DateOnly fechaCierre, string causalCierre, bool tieneBloqueoJudicialVigente = false)
    {
        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta de ahorro ya se encuentra CANCELADA.");
        }

        if (Estado == EstadoCuentaAhorro.Bloqueada || tieneBloqueoJudicialVigente)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-BLOQUEADA-JUDICIAL",
                "Una cuenta BLOQUEADA por orden judicial no se cancela hasta que se levante la orden.");
        }

        if (!SaldoContable.EsCero || !SaldoBloqueado.EsCero || !InteresAcumulado.EsCero)
        {
            return Error.Funcional(
                "E-AHO-CIERRE-CON-SALDO",
                "No se puede cancelar una cuenta de ahorro que mantenga saldo contable, saldo bloqueado o interés acumulado pendiente.");
        }

        if (fechaCierre == default || fechaCierre < FechaApertura)
        {
            return Error.Funcional(
                "E-AHO-FECHA-CIERRE",
                "La fecha de cierre no puede ser anterior a la fecha de apertura de la cuenta.");
        }

        var causalLimpia = causalCierre?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(causalLimpia) || causalLimpia.Length > 30)
        {
            return Error.Funcional(
                "E-AHO-CAUSAL-CIERRE",
                "La causal de cierre es obligatoria y no debe superar 30 caracteres.");
        }

        Estado = EstadoCuentaAhorro.Cancelada;
        FechaCierre = fechaCierre;
        CausalCierre = causalLimpia;
        return Resultado.Exito();
    }

    /// <summary>
    /// Aplica una retención monetaria sobre el saldo disponible de la cuenta (<c>CuentaAhorro.bloquear</c>;
    /// ). Si el monto ordenado supera el saldo disponible,
    /// retiene únicamente hasta el disponible vigente.
    /// </summary>
    public Resultado<(Dinero MontoRetenido, bool LimitadoAlDisponible)> Bloquear(
        Dinero montoOrdenado,
        Dinero saldoDisponibleActual)
    {
        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite nuevas medidas de bloqueo o retención.");
        }

        if (montoOrdenado.Centavos <= 0 || montoOrdenado.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto de retención ordenado debe ser mayor que cero y no superar el máximo permitido.");
        }

        var disponibleCentavos = Math.Max(0L, Math.Min(saldoDisponibleActual.Centavos, SaldoDisponible.Centavos));
        var limitado = montoOrdenado.Centavos > disponibleCentavos;
        var retenidoCentavos = limitado ? disponibleCentavos : montoOrdenado.Centavos;

        long nuevoSaldoBloqueado;
        try
        {
            nuevoSaldoBloqueado = checked(SaldoBloqueado.Centavos + retenidoCentavos);
        }
        catch (OverflowException)
        {
            return Error.Funcional("E-AHO-MONTO-INVALIDO", "El saldo bloqueado resultante supera el máximo permitido.");
        }

        if (nuevoSaldoBloqueado > MontoMaximoCentavos)
        {
            return Error.Funcional("E-AHO-MONTO-INVALIDO", "El saldo bloqueado resultante supera el máximo permitido.");
        }

        SaldoBloqueado = Dinero.DeCentavos(nuevoSaldoBloqueado);
        return (Dinero.DeCentavos(retenidoCentavos), limitado);
    }

    /// <summary>
    /// Inmoviliza totalmente la cuenta pasándola a estado <c>BLOQUEADA</c> hasta el levantamiento judicial
    /// (<c>CuentaAhorro.inmovilizar</c>).
    /// </summary>
    public Resultado Inmovilizar()
    {
        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no puede inmovilizarse.");
        }

        if (Estado == EstadoCuentaAhorro.Bloqueada)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-BLOQUEADA",
                "La cuenta ya se encuentra en estado BLOQUEADA.");
        }

        Estado = EstadoCuentaAhorro.Bloqueada;
        return Resultado.Exito();
    }

    /// <summary>
    /// Levanta la inmovilización de una cuenta <c>BLOQUEADA</c> devolviéndola a estado <c>ACTIVA</c>
    /// cuando no subsisten otras órdenes inmovilizantes vigentes (<c>CuentaAhorro.levantarInmovilizacion</c>;
    /// ).
    /// </summary>
    public Resultado LevantarInmovilizacion(bool tieneOtrasInmovilizacionesVigentes = false)
    {
        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite levantamiento de inmovilización.");
        }

        if (Estado != EstadoCuentaAhorro.Bloqueada)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-NO-BLOQUEADA",
                "La cuenta no se encuentra en estado BLOQUEADA.");
        }

        if (!tieneOtrasInmovilizacionesVigentes)
        {
            Estado = EstadoCuentaAhorro.Activa;
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Libera un monto previamente retenido en el saldo bloqueado de la cuenta (<c>CuentaAhorro.liberar</c>;
    /// ).
    /// </summary>
    public Resultado Liberar(Dinero montoLiberado)
    {
        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite liberación de bloqueos.");
        }

        if (montoLiberado.Centavos < 0 || montoLiberado.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto a liberar no puede ser negativo ni superar el máximo permitido.");
        }

        if (montoLiberado > SaldoBloqueado)
        {
            return Error.Funcional("E-AHO-SALDO-BLOQUEADO", "La liberación supera el saldo bloqueado.");
        }

        var nuevoBloqueado = SaldoBloqueado.Centavos - montoLiberado.Centavos;
        SaldoBloqueado = Dinero.DeCentavos(nuevoBloqueado);
        return Resultado.Exito();
    }

    /// <summary>
    /// Ajusta el saldo bloqueado cuando un juez modifica el monto de una retención <c>RETENCION_PLA</c>
    ///
    /// </summary>
    public Resultado AjustarSaldoBloqueado(Dinero montoAnterior, Dinero montoNuevo)
    {
        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite modificaciones sobre sus bloqueos.");
        }

        if (montoAnterior.Centavos < 0 || montoNuevo.Centavos < 0 || montoNuevo.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional("E-AHO-MONTO-INVALIDO", "El monto del bloqueo no es válido.");
        }

        if (montoAnterior > SaldoBloqueado || montoNuevo.Centavos > SaldoDisponible.Centavos + montoAnterior.Centavos)
        {
            return Error.Funcional("E-AHO-SALDO-BLOQUEADO", "El ajuste no respeta los fondos disponibles y bloqueados.");
        }

        SaldoBloqueado = SaldoBloqueado - montoAnterior + montoNuevo;
        return Resultado.Exito();
    }

    /// <summary>
    /// Debita fondos de la cuenta por orden judicial de traslado a la cuenta única del BCE
    /// generando el movimiento <c>'D'</c> respaldado.
    /// </summary>
    public Resultado<MovimientoAhorro> DebitarPorTrasladoJudicial(
        Guid movimientoId,
        Guid transaccionId,
        Guid versionProductoId,
        Dinero monto,
        DateOnly fechaValor)
    {
        if (movimientoId == Guid.Empty || transaccionId == Guid.Empty || versionProductoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-AHO-IDENTIFICADOR",
                "El traslado judicial requiere identificadores válidos de movimiento, transacción y condiciones.");
        }

        if (monto.Centavos <= 0 || monto.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto del traslado judicial debe ser mayor que cero.");
        }

        if (fechaValor == default || fechaValor < FechaApertura)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "La fecha valor del traslado judicial es obligatoria.");
        }

        if (Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite movimientos.");
        }

        // El servicio ya liberó la retención judicial correspondiente. Las demás siguen vigentes.
        return DebitarInterno(movimientoId, transaccionId, versionProductoId, monto, fechaValor);
    }

    private Resultado<MovimientoAhorro> DebitarInterno(
        Guid movimientoId, Guid transaccionId, Guid versionProductoId, Dinero monto, DateOnly fechaValor,
        bool reactivar = false)
    {
        if (Contrato?.VersionProductoId != versionProductoId)
        {
            return Error.Funcional("E-AHO-CONTRATO", "El movimiento no corresponde a la versión contratada.");
        }

        if (monto > SaldoContable)
        {
            return Error.Funcional("E-AHO-SALDO-INSUFICIENTE", "El débito supera el saldo de la cuenta.");
        }

        if (monto > SaldoDisponible)
        {
            return Error.Funcional("E-AHO-SALDO-BLOQUEADO", "El débito afecta fondos bloqueados vigentes.");
        }

        if (UltimaSecuenciaMovimiento == int.MaxValue)
        {
            return Error.Funcional("E-AHO-SECUENCIA-LIMITE", "La cuenta alcanzó el máximo de movimientos secuenciales.");
        }

        var saldoResultante = SaldoContable - monto;
        var movimiento = new MovimientoAhorro(movimientoId, transaccionId, CuentaAhorroId, versionProductoId,
            "D", monto, saldoResultante, fechaValor, UltimaSecuenciaMovimiento + 1);

        SaldoContable = saldoResultante;
        FechaUltimoMovimiento = fechaValor;
        UltimaSecuenciaMovimiento = movimiento.SecuenciaMovimiento;
        if (reactivar && Estado == EstadoCuentaAhorro.Inactiva)
        {
            Estado = EstadoCuentaAhorro.Activa;
        }

        _movimientos.Add(movimiento);
        return movimiento;
    }

    /// <summary>Reconstruye una cuenta de ahorro persistida desde almacenamiento confiable.</summary>
    public static CuentaAhorro Reconstruir(
        Guid cuentaAhorroId,
        Guid socioId,
        string numeroCuenta,
        string tipoCuenta,
        string tipoDeposito,
        DateOnly fechaApertura,
        Dinero saldoContable,
        Dinero saldoBloqueado,
        Dinero interesAcumulado,
        Dinero saldoPromedioMes,
        DateOnly? fechaUltimoMovimiento,
        EstadoCuentaAhorro estado,
        DateOnly? fechaCierre,
        string? causalCierre,
        Guid? productoId = null,
        Guid? versionProductoId = null,
        int ultimaSecuenciaMovimiento = 0)
    {
        var cuenta = new CuentaAhorro(
            cuentaAhorroId,
            socioId,
            numeroCuenta,
            tipoCuenta,
            tipoDeposito,
            fechaApertura,
            saldoContable,
            saldoBloqueado,
            interesAcumulado,
            saldoPromedioMes,
            fechaUltimoMovimiento,
            estado,
            fechaCierre,
            causalCierre,
            productoId,
            versionProductoId,
            ultimaSecuenciaMovimiento);

        return cuenta;
    }

    /// <summary>Convierte texto canónico de <c>aho_cuenta_ahorro.estado</c> hacia <see cref="EstadoCuentaAhorro"/>.</summary>
    public static Resultado<EstadoCuentaAhorro> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ACTIVA" => EstadoCuentaAhorro.Activa,
            "INACTIVA" => EstadoCuentaAhorro.Inactiva,
            "BLOQUEADA" => EstadoCuentaAhorro.Bloqueada,
            "CANCELADA" => EstadoCuentaAhorro.Cancelada,
            _ => Error.Funcional("E-AHO-ESTADO-INVALIDO", "El estado de la cuenta de ahorro indicado no es válido."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>aho_cuenta_ahorro.estado</c>.</summary>
    public static string EstadoComoTexto(EstadoCuentaAhorro estado) => estado switch
    {
        EstadoCuentaAhorro.Activa => "ACTIVA",
        EstadoCuentaAhorro.Inactiva => "INACTIVA",
        EstadoCuentaAhorro.Bloqueada => "BLOQUEADA",
        EstadoCuentaAhorro.Cancelada => "CANCELADA",
        _ => throw new InvalidOperationException("Estado de cuenta de ahorro no soportado."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>aho_cuenta_ahorro.estado</c>.</summary>
    public string EstadoComoTexto() => EstadoComoTexto(Estado);
}
