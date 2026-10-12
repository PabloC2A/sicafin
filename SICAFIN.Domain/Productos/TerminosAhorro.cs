using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos;

/// <summary>
/// Cada cuánto el interés devengado se suma al saldo para generar a su vez interés
/// (<c>interestCompoundingPeriodType</c> de Fineract; los valores son los suyos).
/// </summary>
public enum PeriodoCapitalizacion
{
    Diaria = 1,
    Mensual = 4,
    Trimestral = 5,
    Semestral = 6,
    Anual = 7
}

/// <summary>
/// Cada cuánto el interés se abona a la cuenta (<c>interestPostingPeriodType</c>). Los de aniversario cuentan desde
/// el día de apertura de la cuenta y no desde el fin de calendario.
/// </summary>
public enum PeriodoAbono
{
    Diario = 1,
    Mensual = 4,
    Trimestral = 5,
    Semestral = 6,
    Anual = 7,
    AniversarioMensual = 8,
    AniversarioTrimestral = 9,
    AniversarioSemestral = 10,
    AniversarioAnual = 11
}

/// <summary>Sobre qué saldo se calcula el interés (<c>interestCalculationType</c>).</summary>
public enum MetodoSaldoInteres
{
    SaldoDiario = 1,
    SaldoPromedioDiario = 2
}

/// <summary>Unidad del plazo de bloqueo inicial de una cuenta (<c>lockinPeriodFrequencyType</c>).</summary>
public enum UnidadBloqueo
{
    Dias = 0,
    Semanas = 1,
    Meses = 2,
    Anios = 3
}

/// <summary>
/// Los términos de una cuenta de ahorro que fija el producto y que la cuenta copia al abrirse
/// (<c>SavingsAccount</c> los toma del <c>SavingsProduct</c>, <c>SavingsAccount.java:398-460</c>): cambiar el producto
/// después no toca las cuentas que ya existen. Se valida con las reglas de <c>SavingsProductDataValidator</c>.
/// </summary>
/// <remarks>
/// La tasa nominal, la retención de impuesto y la contabilidad no están aquí: el producto y la cuenta ya los guardan
/// por separado. La inactividad tampoco: Fineract no la copia, la lee del producto (<see cref="InactividadAhorro"/>).
/// Los importes son USD con dos decimales. Un importe que Fineract deja nulo por no aplicar se guarda en cero.
/// </remarks>
public sealed class TerminosAhorro : ValueObject
{
    /// <summary>Días del año del cálculo de interés: 360, 364 o 365 (lo fija cada caja).</summary>
    public static readonly IReadOnlyList<int> DiasDelAnioPermitidos = [360, 364, 365];

    /// <summary>
    /// Los términos por defecto, en una instancia nueva cada vez: EF no admite que dos dueños (un producto y una cuenta)
    /// compartan el mismo objeto de valor.
    /// </summary>
    public static TerminosAhorro PorDefecto => Crear();

    public PeriodoCapitalizacion Capitalizacion { get; private set; }
    public PeriodoAbono Abono { get; private set; }
    public MetodoSaldoInteres MetodoSaldo { get; private set; }
    public int DiasDelAnio { get; private set; }

    /// <summary>Depósito mínimo para abrir la cuenta (<c>minRequiredOpeningBalance</c>).</summary>
    public decimal SaldoMinimoApertura { get; private set; }

    /// <summary>Plazo en el que la cuenta no admite retiros desde su activación (<c>lockinPeriod</c>); frecuencia y unidad van juntas.</summary>
    public int? BloqueoFrecuencia { get; private set; }
    public UnidadBloqueo? BloqueoUnidad { get; private set; }

    /// <summary>¿El retiro por transferencia paga la comisión de retiro? (<c>withdrawalFeeForTransfers</c>)</summary>
    public bool ComisionRetiroEnTransferencias { get; private set; }

    /// <summary>Sobregiro (<c>allowOverdraft</c>): apagado por defecto. Si no se permite, los tres importes quedan en cero.</summary>
    public bool PermiteSobregiro { get; private set; }
    public decimal LimiteSobregiro { get; private set; }
    public decimal TasaSobregiroAnual { get; private set; }
    public decimal SaldoMinimoInteresSobregiro { get; private set; }

    /// <summary>Saldo que el retiro no puede dejar por debajo (<c>enforceMinRequiredBalance</c> y <c>minRequiredBalance</c>).</summary>
    public bool ExigeSaldoMinimo { get; private set; }
    public decimal SaldoMinimoRequerido { get; private set; }

    /// <summary>Gravamen (<c>lienAllowed</c> y <c>maxAllowedLienLimit</c>): fondos de la cuenta afectados a una obligación.</summary>
    public bool PermiteGravamen { get; private set; }
    public decimal LimiteGravamen { get; private set; }

    /// <summary>Saldo desde el cual la cuenta gana interés (<c>minBalanceForInterestCalculation</c>); cero = todo el saldo.</summary>
    public decimal SaldoMinimoParaInteres { get; private set; }

    private TerminosAhorro() { }

    /// <summary>Una copia con los mismos valores: cada dueño guarda su propia instancia.</summary>
    public TerminosAhorro Copia() => (TerminosAhorro)MemberwiseClone();

    /// <summary>
    /// Hasta cuándo la cuenta no admite retiros: la fecha de activación más el plazo del bloqueo en su unidad
    /// (<c>calculateDateAccountIsLockedUntil</c>). Nulo si no hay bloqueo. Los meses y los años se acortan al último día
    /// del mes de llegada, como <c>plusMonths</c> de Java: 31 de enero más un mes es el último día de febrero.
    /// </summary>
    public DateOnly? FinDelBloqueoDesde(DateOnly activacion) => (BloqueoFrecuencia, BloqueoUnidad) switch
    {
        ({ } n, UnidadBloqueo.Dias) => activacion.AddDays(n),
        ({ } n, UnidadBloqueo.Semanas) => activacion.AddDays(7 * n),
        ({ } n, UnidadBloqueo.Meses) => activacion.AddMonths(n),
        ({ } n, UnidadBloqueo.Anios) => activacion.AddYears(n),
        _ => null
    };

    /// <summary>
    /// Que lo pactado para una cuenta no exceda lo que el producto permite (<c>validateAccountValuesWithProduct</c>: el
    /// límite de sobregiro de la cuenta no puede superar el del producto). Fineract solo lo compara cuando el producto
    /// tiene un límite, de modo que una cuenta podía activar un sobregiro que su producto no admitía; aquí el producto
    /// es el techo: lo que no permite, la cuenta no lo puede pactar.
    /// </summary>
    public void ExigirDentroDeLoPermitidoPor(TerminosAhorro producto)
    {
        ArgumentNullException.ThrowIfNull(producto);

        if (PermiteSobregiro && !producto.PermiteSobregiro)
            throw new DomainException("El producto no admite sobregiro: la cuenta no lo puede pactar.");
        if (PermiteSobregiro && LimiteSobregiro > producto.LimiteSobregiro)
            throw new DomainException(
                $"El límite de sobregiro de la cuenta no puede superar el del producto ({producto.LimiteSobregiro:N2}).");

        if (PermiteGravamen && !producto.PermiteGravamen)
            throw new DomainException("El producto no admite gravamen: la cuenta no lo puede pactar.");
        if (PermiteGravamen && LimiteGravamen > producto.LimiteGravamen)
            throw new DomainException(
                $"El límite de gravamen de la cuenta no puede superar el del producto ({producto.LimiteGravamen:N2}).");
    }

    /// <summary>
    /// Un depósito (plazo fijo o programado) no es una libreta a la vista: Fineract rechaza en su producto los términos
    /// propios de la cuenta de ahorro (<c>DepositProductDataValidator</c> los trata como parámetros no soportados) y
    /// limita cómo se combinan el abono y la capitalización
    /// (<c>FixedDepositProduct.validateInterestPostingAndCompoundingPeriodTypes</c>). El depósito mínimo de apertura se
    /// conserva: hasta que la fase 7 traiga el monto mínimo, por defecto y máximo del plazo fijo, es su monto mínimo.
    /// </summary>
    public void ExigirAptoParaDeposito(TipoProductoAhorro tipo)
    {
        if (PermiteSobregiro)
            throw new DomainException($"Un producto {tipo} no admite sobregiro.");
        if (ExigeSaldoMinimo || SaldoMinimoRequerido != 0)
            throw new DomainException($"Un producto {tipo} no admite saldo mínimo requerido.");
        if (PermiteGravamen)
            throw new DomainException($"Un producto {tipo} no admite gravamen.");
        if (SaldoMinimoParaInteres != 0)
            throw new DomainException($"Un producto {tipo} no admite saldo mínimo para generar interés.");
        if (ComisionRetiroEnTransferencias)
            throw new DomainException($"Un producto {tipo} no admite la comisión de retiro en transferencias.");

        // Fineract: posting.period.type.is.less.than.compound.period.type. El abono diario no existe en un depósito, y
        // el interés no se abona más seguido de lo que se capitaliza.
        var capitalizacionMaxima = Abono switch
        {
            PeriodoAbono.Mensual or PeriodoAbono.AniversarioMensual => PeriodoCapitalizacion.Mensual,
            PeriodoAbono.Trimestral or PeriodoAbono.AniversarioTrimestral => PeriodoCapitalizacion.Trimestral,
            PeriodoAbono.Semestral or PeriodoAbono.AniversarioSemestral => PeriodoCapitalizacion.Semestral,
            PeriodoAbono.Anual or PeriodoAbono.AniversarioAnual => PeriodoCapitalizacion.Anual,
            _ => (PeriodoCapitalizacion?)null
        };

        if (capitalizacionMaxima is null)
            throw new DomainException($"El interés de un producto {tipo} no se abona a diario.");
        if (Capitalizacion > capitalizacionMaxima)
            throw new DomainException(
                $"El período de abono de un producto {tipo} no puede ser más corto que el de capitalización.");
    }

    /// <summary>
    /// Valida y normaliza. Un bloqueo sin frecuencia (o con frecuencia cero) es ningún bloqueo; sin sobregiro, sus
    /// importes se ponen en cero; sin gravamen, su límite también.
    /// </summary>
    public static TerminosAhorro Crear(
        PeriodoCapitalizacion capitalizacion = PeriodoCapitalizacion.Mensual,
        PeriodoAbono abono = PeriodoAbono.Mensual,
        MetodoSaldoInteres metodoSaldo = MetodoSaldoInteres.SaldoDiario,
        int diasDelAnio = 365,
        decimal saldoMinimoApertura = 0,
        int? bloqueoFrecuencia = null,
        UnidadBloqueo? bloqueoUnidad = null,
        bool comisionRetiroEnTransferencias = false,
        bool permiteSobregiro = false,
        decimal limiteSobregiro = 0,
        decimal tasaSobregiroAnual = 0,
        decimal saldoMinimoInteresSobregiro = 0,
        bool exigeSaldoMinimo = false,
        decimal saldoMinimoRequerido = 0,
        bool permiteGravamen = false,
        decimal limiteGravamen = 0,
        decimal saldoMinimoParaInteres = 0)
    {
        if (!Enum.IsDefined(capitalizacion))
            throw new DomainException("El período de capitalización del interés no es válido.");
        if (!Enum.IsDefined(abono))
            throw new DomainException("El período de abono del interés no es válido.");
        if (!Enum.IsDefined(metodoSaldo))
            throw new DomainException("El método de saldo para el interés no es válido.");
        if (!DiasDelAnioPermitidos.Contains(diasDelAnio))
            throw new DomainException("Los días del año para el interés deben ser 360, 364 o 365.");

        ExigirMonto(saldoMinimoApertura, "El saldo mínimo de apertura");
        ExigirMonto(saldoMinimoRequerido, "El saldo mínimo requerido");
        ExigirMonto(saldoMinimoParaInteres, "El saldo mínimo para generar interés");
        ExigirMonto(limiteSobregiro, "El límite de sobregiro");
        ExigirMonto(saldoMinimoInteresSobregiro, "El saldo mínimo de sobregiro para interés");
        ExigirMonto(limiteGravamen, "El límite de gravamen");
        ExigirTasa(tasaSobregiroAnual, "La tasa de sobregiro");

        var (frecuencia, unidad) = NormalizarBloqueo(bloqueoFrecuencia, bloqueoUnidad);

        if (!permiteSobregiro)
            (limiteSobregiro, tasaSobregiroAnual, saldoMinimoInteresSobregiro) = (0m, 0m, 0m);
        if (!permiteGravamen)
            limiteGravamen = 0m;

        // Fineract: Overdraft.limit.can.not.be.greater.than.lien.limit.
        if (permiteGravamen && permiteSobregiro && limiteSobregiro > limiteGravamen)
            throw new DomainException("El límite de sobregiro no puede superar el límite de gravamen.");

        return new TerminosAhorro
        {
            Capitalizacion = capitalizacion,
            Abono = abono,
            MetodoSaldo = metodoSaldo,
            DiasDelAnio = diasDelAnio,
            SaldoMinimoApertura = saldoMinimoApertura,
            BloqueoFrecuencia = frecuencia,
            BloqueoUnidad = unidad,
            ComisionRetiroEnTransferencias = comisionRetiroEnTransferencias,
            PermiteSobregiro = permiteSobregiro,
            LimiteSobregiro = limiteSobregiro,
            TasaSobregiroAnual = tasaSobregiroAnual,
            SaldoMinimoInteresSobregiro = saldoMinimoInteresSobregiro,
            ExigeSaldoMinimo = exigeSaldoMinimo,
            SaldoMinimoRequerido = saldoMinimoRequerido,
            PermiteGravamen = permiteGravamen,
            LimiteGravamen = limiteGravamen,
            SaldoMinimoParaInteres = saldoMinimoParaInteres
        };
    }

    private static (int? Frecuencia, UnidadBloqueo? Unidad) NormalizarBloqueo(int? frecuencia, UnidadBloqueo? unidad)
    {
        if (frecuencia < 0)
            throw new DomainException("La frecuencia del bloqueo no puede ser negativa.");
        if (unidad is { } u && !Enum.IsDefined(u))
            throw new DomainException("La unidad del bloqueo no es válida.");

        // Fineract guarda la frecuencia cero como ausencia de bloqueo, y no admite una unidad sin frecuencia.
        if (frecuencia is null or 0)
        {
            if (unidad is not null && frecuencia is null)
                throw new DomainException("La unidad del bloqueo exige su frecuencia.");

            return (null, null);
        }

        if (unidad is null)
            throw new DomainException("La frecuencia del bloqueo exige su unidad.");

        return (frecuencia, unidad);
    }

    private static void ExigirMonto(decimal valor, string que)
    {
        if (valor < 0)
            throw new DomainException($"{que} no puede ser negativo.");
        if (Math.Round(valor, 2) != valor)
            throw new DomainException($"{que} admite máximo 2 decimales (USD).");
    }

    private static void ExigirTasa(decimal tasa, string que)
    {
        if (tasa < 0 || tasa > 100)
            throw new DomainException($"{que} debe estar entre 0 y 100%.");
        if (Math.Round(tasa, 3) != tasa)
            throw new DomainException($"{que} admite máximo 3 decimales.");
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Capitalizacion;
        yield return Abono;
        yield return MetodoSaldo;
        yield return DiasDelAnio;
        yield return SaldoMinimoApertura;
        yield return BloqueoFrecuencia;
        yield return BloqueoUnidad;
        yield return ComisionRetiroEnTransferencias;
        yield return PermiteSobregiro;
        yield return LimiteSobregiro;
        yield return TasaSobregiroAnual;
        yield return SaldoMinimoInteresSobregiro;
        yield return ExigeSaldoMinimo;
        yield return SaldoMinimoRequerido;
        yield return PermiteGravamen;
        yield return LimiteGravamen;
        yield return SaldoMinimoParaInteres;
    }
}

/// <summary>
/// Seguimiento de inactividad del producto (<c>isDormancyTrackingActive</c>, <c>daysToInactive</c>,
/// <c>daysToDormancy</c>, <c>daysToEscheat</c>). Fineract lo lee del producto en el momento de usarlo y no lo copia
/// a las cuentas.
/// </summary>
public sealed class InactividadAhorro : ValueObject
{
    /// <summary>Sin seguimiento, en una instancia nueva cada vez (ver <see cref="TerminosAhorro.PorDefecto"/>).</summary>
    public static InactividadAhorro Ninguna => new();

    public bool SeguimientoActivo { get; private set; }

    /// <summary>Días sin movimiento para que la cuenta pase a inactiva.</summary>
    public int? DiasAInactiva { get; private set; }

    /// <summary>Días sin movimiento para que pase a dormida; mayor que los de inactiva.</summary>
    public int? DiasADormida { get; private set; }

    /// <summary>
    /// Días sin movimiento para que pase a abandonada (<c>escheat</c>: los fondos se reportan como no reclamados);
    /// mayor que los de dormida.
    /// </summary>
    public int? DiasAAbandono { get; private set; }

    private InactividadAhorro() { }

    public InactividadAhorro Copia() => (InactividadAhorro)MemberwiseClone();

    /// <summary>Sin seguimiento los días no aplican y se descartan, como en <c>SavingsProduct.update</c>.</summary>
    public static InactividadAhorro Crear(bool seguimientoActivo, int? diasAInactiva, int? diasADormida, int? diasAAbandono)
    {
        if (!seguimientoActivo)
            return new InactividadAhorro();

        if (diasAInactiva is not > 0)
            throw new DomainException("Los días para pasar a inactiva deben ser mayores a cero.");
        if (diasADormida is not > 0)
            throw new DomainException("Los días para pasar a dormida deben ser mayores a cero.");
        if (diasAAbandono is not > 0)
            throw new DomainException("Los días para pasar a abandonada deben ser mayores a cero.");
        if (diasADormida <= diasAInactiva)
            throw new DomainException("Los días para pasar a dormida deben superar los de inactiva.");
        if (diasAAbandono <= diasADormida)
            throw new DomainException("Los días para pasar a abandonada deben superar los de dormida.");

        return new InactividadAhorro
        {
            SeguimientoActivo = true,
            DiasAInactiva = diasAInactiva,
            DiasADormida = diasADormida,
            DiasAAbandono = diasAAbandono
        };
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return SeguimientoActivo;
        yield return DiasAInactiva;
        yield return DiasADormida;
        yield return DiasAAbandono;
    }
}
