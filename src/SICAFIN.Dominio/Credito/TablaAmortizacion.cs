using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Productos;


namespace SICAFIN.Dominio.Credito;

/// <summary>Estados permitidos por <c>cre_cuota_credito.estado</c>.</summary>
public enum EstadoCuotaCredito
{
    Pendiente,
    Parcial,
    Pagada,
    Vencida,
}

/// <summary>
/// Cuota individual de una tabla de amortización (<c>cre_cuota_credito</c>).
/// </summary>
public sealed class CuotaCredito
{
    private CuotaCredito(
        Guid cuotaId,
        Guid creditoId,
        int numero,
        DateOnly vencimiento,
        int diasPeriodo,
        Dinero capital,
        Dinero interes,
        Dinero capitalPagado,
        Dinero interesPagado,
        Dinero saldoCapitalDespues,
        EstadoCuotaCredito estado)
    {
        CuotaId = cuotaId;
        CreditoId = creditoId;
        Numero = numero;
        Vencimiento = vencimiento;
        DiasPeriodo = diasPeriodo;
        Capital = capital;
        Interes = interes;
        CapitalPagado = capitalPagado;
        InteresPagado = interesPagado;
        SaldoCapitalDespues = saldoCapitalDespues;
        Estado = estado;
    }

    public Guid CuotaId { get; }
    public Guid CreditoId { get; }
    public int Numero { get; }
    public DateOnly Vencimiento { get; }
    public int DiasPeriodo { get; }
    public Dinero Capital { get; }
    public Dinero Interes { get; }
    public Dinero CapitalPagado { get; }
    public Dinero InteresPagado { get; }
    public Dinero SaldoCapitalDespues { get; }
    public EstadoCuotaCredito Estado { get; }

    /// <summary>Valor total de la cuota (capital + interés) en centavos exactos.</summary>
    public Dinero TotalCuota => Capital + Interes;

    /// <summary>Capital pendiente de pago en la cuota.</summary>
    public Dinero CapitalPendiente =>
        Dinero.DeCentavos(Math.Max(0L, checked(Capital.Centavos - CapitalPagado.Centavos)));

    /// <summary>Interés corriente pendiente de pago en la cuota.</summary>
    public Dinero InteresPendiente =>
        Dinero.DeCentavos(Math.Max(0L, checked(Interes.Centavos - InteresPagado.Centavos)));

    /// <summary>Devuelve una nueva instancia de la cuota con el abono aplicado.</summary>
    internal CuotaCredito ConPagoAplicado(
        Dinero capitalAdicional,
        Dinero interesAdicional,
        EstadoCuotaCredito nuevoEstado) =>
        new(
            CuotaId,
            CreditoId,
            Numero,
            Vencimiento,
            DiasPeriodo,
            Capital,
            Interes,
            CapitalPagado + capitalAdicional,
            InteresPagado + interesAdicional,
            SaldoCapitalDespues,
            nuevoEstado);

    /// <summary>Crea una nueva cuota pendiente para la tabla de amortización.</summary>
    public static CuotaCredito CrearPendiente(
        Guid cuotaId,
        Guid creditoId,
        int numero,
        DateOnly vencimiento,
        int diasPeriodo,
        Dinero capital,
        Dinero interes,
        Dinero saldoCapitalDespues) =>
        new(
            cuotaId,
            creditoId,
            numero,
            vencimiento,
            diasPeriodo,
            capital,
            interes,
            Dinero.Cero,
            Dinero.Cero,
            saldoCapitalDespues,
            EstadoCuotaCredito.Pendiente);

    /// <summary>Reconstruye una cuota desde almacenamiento confiable.</summary>
    public static CuotaCredito Reconstruir(
        Guid cuotaId,
        Guid creditoId,
        int numero,
        DateOnly vencimiento,
        int diasPeriodo,
        Dinero capital,
        Dinero interes,
        Dinero capitalPagado,
        Dinero interesPagado,
        Dinero saldoCapitalDespues,
        EstadoCuotaCredito estado) =>
        new(
            cuotaId,
            creditoId,
            numero,
            vencimiento,
            diasPeriodo,
            capital,
            interes,
            capitalPagado,
            interesPagado,
            saldoCapitalDespues,
            estado);

    /// <summary>Devuelve el literal canónico persistido en <c>cre_cuota_credito.estado</c>.</summary>
    public string EstadoComoTexto() => Estado switch
    {
        EstadoCuotaCredito.Pendiente => "PENDIENTE",
        EstadoCuotaCredito.Parcial => "PARCIAL",
        EstadoCuotaCredito.Pagada => "PAGADA",
        EstadoCuotaCredito.Vencida => "VENCIDA",
        _ => throw new InvalidOperationException("Estado de cuota de crédito no soportado."),
    };

    /// <summary>Convierte un literal de base de datos a <see cref="EstadoCuotaCredito"/>.</summary>
    public static Resultado<EstadoCuotaCredito> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "PENDIENTE" => EstadoCuotaCredito.Pendiente,
            "PARCIAL" => EstadoCuotaCredito.Parcial,
            "PAGADA" => EstadoCuotaCredito.Pagada,
            "VENCIDA" => EstadoCuotaCredito.Vencida,
            _ => Error.Funcional("E-CRE-ESTADO-CUOTA", "El estado de la cuota de crédito no es válido."),
        };
}

/// <summary>
/// Estrategia de generación de tabla de amortización (<c>IMetodoAmortizacion.generarTabla</c>;
/// ). Solo se admiten los métodos <c>FRANCES</c> y <c>ALEMAN</c>.
/// </summary>
public interface IMetodoAmortizacion
{
    /// <summary>Método de amortización implementado.</summary>
    MetodoAmortizacion Metodo { get; }

    /// <summary>
    /// Genera la tabla de amortización exacta en centavos (<see cref="Dinero"/>) y calcula la tasa
    /// efectiva anual (TIE) mediante TIR anualizada descontando retenciones/cargos iniciales.
    /// </summary>
    Resultado<TablaAmortizacion> GenerarTabla(
        Guid creditoId,
        Dinero monto,
        int numeroCuotas,
        Tasa tasaNominalAnual,
        int baseDiasAnio,
        DateOnly fechaConcesion,
        DateOnly? fechaPrimerVencimiento = null,
        Dinero? retencionesIniciales = null);
}

/// <summary>Fábrica de estrategias de amortización (solo <c>FRANCES</c> y <c>ALEMAN</c>).</summary>
public static class FabricaMetodoAmortizacion
{
    /// <summary>Obtiene la implementación de <see cref="IMetodoAmortizacion"/> para el método indicado.</summary>
    public static Resultado<IMetodoAmortizacion> Crear(MetodoAmortizacion metodo) => metodo switch
    {
        MetodoAmortizacion.Frances => new MetodoAmortizacionFrances(),
        MetodoAmortizacion.Aleman => new MetodoAmortizacionAleman(),
        _ => Error.Funcional(
            "E-CRE-METODO-INVALIDO",
            "El método de amortización debe ser FRANCES o ALEMAN; no existe método flat."),
    };

    /// <summary>Convierte un literal textual a <see cref="MetodoAmortizacion"/> rechazando variantes no admitidas como FLAT.</summary>
    public static Resultado<MetodoAmortizacion> ParsearMetodo(string? metodo) =>
        (metodo?.Trim().ToUpperInvariant()) switch
        {
            "FRANCES" or "FRANCÉS" => MetodoAmortizacion.Frances,
            "ALEMAN" or "ALEMÁN" => MetodoAmortizacion.Aleman,
            _ => Error.Funcional(
                "E-CRE-METODO-INVALIDO",
                "El método de amortización debe ser FRANCES o ALEMAN; no existe método flat."),
        };

    /// <summary>Devuelve el literal canónico persistido en base de datos.</summary>
    public static string MetodoComoTexto(MetodoAmortizacion metodo) => metodo switch
    {
        MetodoAmortizacion.Frances => "FRANCES",
        MetodoAmortizacion.Aleman => "ALEMAN",
        _ => throw new InvalidOperationException("Método de amortización no soportado."),
    };
}

/// <summary>Método de amortización francés (cuota constante).</summary>
public sealed class MetodoAmortizacionFrances : IMetodoAmortizacion
{
    /// <inheritdoc />
    public MetodoAmortizacion Metodo => MetodoAmortizacion.Frances;

    /// <inheritdoc />
    public Resultado<TablaAmortizacion> GenerarTabla(
        Guid creditoId,
        Dinero monto,
        int numeroCuotas,
        Tasa tasaNominalAnual,
        int baseDiasAnio,
        DateOnly fechaConcesion,
        DateOnly? fechaPrimerVencimiento = null,
        Dinero? retencionesIniciales = null) =>
        TablaAmortizacion.Generar(
            creditoId,
            Metodo,
            monto,
            numeroCuotas,
            tasaNominalAnual,
            baseDiasAnio,
            fechaConcesion,
            fechaPrimerVencimiento,
            retencionesIniciales);
}

/// <summary>Método de amortización alemán (capital constante e interés sobre saldos).</summary>
public sealed class MetodoAmortizacionAleman : IMetodoAmortizacion
{
    /// <inheritdoc />
    public MetodoAmortizacion Metodo => MetodoAmortizacion.Aleman;

    /// <inheritdoc />
    public Resultado<TablaAmortizacion> GenerarTabla(
        Guid creditoId,
        Dinero monto,
        int numeroCuotas,
        Tasa tasaNominalAnual,
        int baseDiasAnio,
        DateOnly fechaConcesion,
        DateOnly? fechaPrimerVencimiento = null,
        Dinero? retencionesIniciales = null) =>
        TablaAmortizacion.Generar(
            creditoId,
            Metodo,
            monto,
            numeroCuotas,
            tasaNominalAnual,
            baseDiasAnio,
            fechaConcesion,
            fechaPrimerVencimiento,
            retencionesIniciales);
}

/// <summary>
/// Tabla de amortización exacta en centavos (<see cref="Dinero"/>) y cálculo de tasa efectiva anual
/// (TIE) mediante TIR anualizada sobre flujos netos entregados.
/// </summary>
public sealed class TablaAmortizacion
{
    /// <summary>Días comerciales de un período mensual regular.</summary>
    public const int DiasPeriodoMensualRegular = 30;

    /// <summary>Plazo máximo legal permitido respecto a la fecha de concesión en años.</summary>
    public const int PlazoMaximoAnios = 30;

    private const int IteracionesBiseccionTie = 96;

    private TablaAmortizacion(
        MetodoAmortizacion metodo,
        int baseDiasAnio,
        Tasa tasaNominalAnual,
        Tasa tasaEfectivaAnual,
        Dinero montoCapital,
        Dinero retencionesIniciales,
        IReadOnlyList<CuotaCredito> cuotas)
    {
        Metodo = metodo;
        BaseDiasAnio = baseDiasAnio;
        TasaNominalAnual = tasaNominalAnual;
        TasaEfectivaAnual = tasaEfectivaAnual;
        MontoCapital = montoCapital;
        RetencionesIniciales = retencionesIniciales;
        Cuotas = Array.AsReadOnly([.. cuotas]);
        TotalInteres = Dinero.DeCentavos(cuotas.Sum(static c => c.Interes.Centavos));
        TotalPagar = MontoCapital + TotalInteres;
        FechaVencimientoFinal = cuotas[^1].Vencimiento;
    }

    public MetodoAmortizacion Metodo { get; }
    public int BaseDiasAnio { get; }
    public Tasa TasaNominalAnual { get; }
    public Tasa TasaEfectivaAnual { get; }
    public Dinero MontoCapital { get; }
    public Dinero RetencionesIniciales { get; }
    public Dinero TotalInteres { get; }
    public Dinero TotalPagar { get; }
    public DateOnly FechaVencimientoFinal { get; }
    public IReadOnlyList<CuotaCredito> Cuotas { get; }

    /// <summary>
    /// Genera una tabla de amortización completa cerrando el saldo en cero en la última cuota y
    /// calculando la TIE anualizada desde los flujos de caja descontando retenciones/cargos iniciales.
    /// </summary>
    internal static Resultado<TablaAmortizacion> Generar(
        Guid creditoId,
        MetodoAmortizacion metodo,
        Dinero monto,
        int numeroCuotas,
        Tasa tasaNominalAnual,
        int baseDiasAnio,
        DateOnly fechaConcesion,
        DateOnly? fechaPrimerVencimiento,
        Dinero? retencionesIniciales)
    {
        if (creditoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
        }

        if (!Enum.IsDefined(metodo))
        {
            return Error.Funcional(
                "E-CRE-METODO-INVALIDO",
                "El método de amortización debe ser FRANCES o ALEMAN; no existe método flat.");
        }

        if (monto.Centavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-CRE-MONTO-INVALIDO", "El monto del crédito debe ser mayor que cero.");
        }

        if (numeroCuotas <= 0)
        {
            return Error.Funcional("E-CRE-PLAZO-INVALIDO", "El número de cuotas debe ser mayor que cero.");
        }

        if (tasaNominalAnual.Millonesimas is <= 0 or > Tasa.MaximoMillonesimas)
        {
            return Error.Funcional("E-CRE-TASA-INVALIDA", "La tasa nominal anual debe ser mayor que cero.");
        }

        if (baseDiasAnio <= 0)
        {
            return Error.Funcional("E-CRE-BASE-DIAS", "La base de días del año vigente debe ser mayor que cero.");
        }

        if (fechaConcesion == default)
        {
            return Error.Funcional("E-CRE-FECHA-CONCESION", "La fecha de concesión es obligatoria.");
        }

        var retenciones = retencionesIniciales ?? Dinero.Cero;
        if (retenciones.Centavos < 0)
        {
            return Error.Funcional("E-CRE-RETENCION-INVALIDA", "Las retenciones iniciales no pueden ser negativas.");
        }

        if (retenciones >= monto)
        {
            return Error.Funcional(
                "E-CRE-RETENCION-SUPERA-MONTO",
                "Las retenciones y cargos iniciales no pueden ser iguales o superiores al monto concedido.");
        }

        var inicio = fechaPrimerVencimiento ?? fechaConcesion;
        var mesesDisponibles = ((9999 - inicio.Year) * 12) + 12 - inicio.Month;
        if (numeroCuotas > PlazoMaximoAnios * 12 + 1 || numeroCuotas - (fechaPrimerVencimiento.HasValue ? 1 : 0) > mesesDisponibles)
        {
            return Error.Funcional("E-CRE-PLAZO-SUPERA-MAXIMO", "El plazo excede el calendario permitido.");
        }

        var primerVencimiento = fechaPrimerVencimiento ?? fechaConcesion.AddMonths(1);
        if (primerVencimiento <= fechaConcesion)
        {
            return Error.Funcional(
                "E-CRE-FECHA-VENCIMIENTO",
                "La fecha del primer vencimiento debe ser posterior a la fecha de concesión.");
        }

        var diasPrimerPeriodo = fechaPrimerVencimiento is not null
            ? primerVencimiento.DayNumber - fechaConcesion.DayNumber
            : DiasPeriodoMensualRegular;

        if (diasPrimerPeriodo <= 0)
        {
            return Error.Funcional(
                "E-CRE-FECHA-VENCIMIENTO",
                "Los días del primer período deben ser mayores que cero.");
        }

        var vencimientoFinal = fechaPrimerVencimiento is null
            ? fechaConcesion.AddMonths(numeroCuotas)
            : primerVencimiento.AddMonths(numeroCuotas - 1);

        if (fechaConcesion.Year <= 9999 - PlazoMaximoAnios && vencimientoFinal > fechaConcesion.AddYears(PlazoMaximoAnios))
        {
            return Error.Funcional(
                "E-CRE-PLAZO-SUPERA-MAXIMO",
                $"La fecha de vencimiento final no puede superar {PlazoMaximoAnios} años desde la concesión.");
        }

        var tasaProporcion = tasaNominalAnual.AProporcion();
        var cuotaObjetivoFrances = metodo == MetodoAmortizacion.Frances
            ? CalcularCuotaObjetivoFrances(monto.Centavos, numeroCuotas, tasaProporcion, baseDiasAnio)
            : 0L;

        var capitalFijoAleman = metodo == MetodoAmortizacion.Aleman
            ? checked((long)Math.Round((decimal)monto.Centavos / numeroCuotas, 0, MidpointRounding.AwayFromZero))
            : 0L;

        var cuotas = new List<CuotaCredito>(numeroCuotas);
        var saldoRestante = monto.Centavos;
        var totalPagar = monto.Centavos;

        for (var numero = 1; numero <= numeroCuotas; numero++)
        {
            var diasPeriodo = numero == 1 ? diasPrimerPeriodo : DiasPeriodoMensualRegular;
            var vencimiento = numero == 1
                ? primerVencimiento
                : fechaPrimerVencimiento is null
                    ? fechaConcesion.AddMonths(numero)
                    : primerVencimiento.AddMonths(numero - 1);

            var tasaPeriodo = tasaProporcion * diasPeriodo / baseDiasAnio;
            var interes = Math.Round(saldoRestante * tasaPeriodo, 0, MidpointRounding.AwayFromZero);
            if (interes > Dinero.MaximoCentavos - totalPagar)
            {
                return Error.Funcional("E-CRE-MONTO-INVALIDO", "El total a pagar excede el límite permitido.");
            }

            var interesCentavos = (long)interes;
            totalPagar += interesCentavos;

            long capitalCentavos;
            if (numero == numeroCuotas)
            {
                capitalCentavos = saldoRestante;
                saldoRestante = 0L;
            }
            else if (metodo == MetodoAmortizacion.Frances)
            {
                var abonoDeseado = cuotaObjetivoFrances - interesCentavos;
                capitalCentavos = abonoDeseado <= 0L
                    ? 0L
                    : Math.Min(saldoRestante, abonoDeseado);
                saldoRestante -= capitalCentavos;
            }
            else
            {
                capitalCentavos = Math.Min(saldoRestante, capitalFijoAleman);
                saldoRestante -= capitalCentavos;
            }

            cuotas.Add(CuotaCredito.CrearPendiente(
                Guid.CreateVersion7(),
                creditoId,
                numero,
                vencimiento,
                diasPeriodo,
                Dinero.DeCentavos(capitalCentavos),
                Dinero.DeCentavos(interesCentavos),
                Dinero.DeCentavos(saldoRestante)));
        }

        var tie = EvaluarTasaEfectivaAnual(
            monto.Centavos - retenciones.Centavos,
            cuotas,
            baseDiasAnio);

        if (tie.EsFallo)
        {
            return tie.Error;
        }

        return new TablaAmortizacion(
            metodo,
            baseDiasAnio,
            tasaNominalAnual,
            tie.Valor,
            monto,
            retenciones,
            cuotas);
    }

    /// <summary>
    /// Calcula la tasa efectiva anual (TIE) mediante la TIR anualizada exacta de los flujos de caja
    /// desde la tabla de cuotas y el flujo neto entregado al desembolso, sin usar <c>float</c> ni <c>double</c>.
    /// </summary>
    public static Tasa CalcularTasaEfectivaAnual(
        long flujoNetoEntregadoCentavos,
        IReadOnlyList<CuotaCredito> cuotas,
        int baseDiasAnio)
    {
        var calculo = EvaluarTasaEfectivaAnual(flujoNetoEntregadoCentavos, cuotas, baseDiasAnio);
        return calculo.EsExito ? calculo.Valor : throw new ArgumentException(calculo.Error.Mensaje, nameof(cuotas));
    }

    public static Resultado<Tasa> EvaluarTasaEfectivaAnual(
        long flujoNetoEntregadoCentavos,
        IReadOnlyList<CuotaCredito> cuotas,
        int baseDiasAnio)
    {
        ArgumentNullException.ThrowIfNull(cuotas);
        if (flujoNetoEntregadoCentavos <= 0 || cuotas.Count == 0 || baseDiasAnio <= 0)
        {
            return Error.Funcional("E-CRE-TIE-FLUJO", "La tasa requiere un flujo positivo, cuotas y una base de días válida.");
        }

        var flujos = new (decimal Monto, int DiasAcumulados)[cuotas.Count];
        var diasAcumulados = 0;
        var sumaFlujos = 0m;
        for (var i = 0; i < cuotas.Count; i++)
        {
            if (cuotas[i] is not { DiasPeriodo: > 0 } cuota || cuota.DiasPeriodo > int.MaxValue - diasAcumulados)
            {
                return Error.Funcional("E-CRE-TIE-FLUJO", "El período de la cuota no es válido.");
            }

            diasAcumulados += cuota.DiasPeriodo;
            var total = (decimal)cuotas[i].TotalCuota.Centavos;
            flujos[i] = (total, diasAcumulados);
            sumaFlujos += total;
        }

        var flujoNeto = (decimal)flujoNetoEntregadoCentavos;
        if (sumaFlujos <= flujoNeto)
        {
            return Tasa.Cero;
        }

        // Factor diario d = (1 + TIE)^(1 / baseDiasAnio), de modo que (1 + TIE)^(D / baseDiasAnio) = d^D.
        var bajo = 1m;
        var alto = 1.002m;

        while (ValorPresente(alto, flujos) > flujoNeto)
        {
            if (alto >= 1m + (decimal)Tasa.MaximoMillonesimas / Tasa.CienPorCientoMillonesimas)
            {
                return Error.Funcional("E-CRE-TIE-RANGO", "La tasa efectiva excede el límite representable.");
            }

            alto = 1m + ((alto - 1m) * 2m);
        }

        for (var iter = 0; iter < IteracionesBiseccionTie; iter++)
        {
            var medio = (bajo + alto) / 2m;
            if (ValorPresente(medio, flujos) > flujoNeto)
            {
                bajo = medio;
            }
            else
            {
                alto = medio;
            }
        }

        var factorDiario = (bajo + alto) / 2m;
        var factorAnual = PotenciaSegura(factorDiario, baseDiasAnio);
        if (factorAnual is null || factorAnual.Value - 1m > (decimal)Tasa.MaximoMillonesimas / Tasa.CienPorCientoMillonesimas)
        {
            return Error.Funcional("E-CRE-TIE-RANGO", "La tasa efectiva excede el límite representable.");
        }

        return Tasa.DeProporcion(factorAnual.Value - 1m);
    }

    internal static long CalcularCuotaObjetivoFrances(
        long capitalCentavos,
        int numeroCuotas,
        decimal tasaNominalAnual,
        int baseDiasAnio)
    {
        var iRegular = tasaNominalAnual * DiasPeriodoMensualRegular / baseDiasAnio;
        if (iRegular == 0m)
        {
            return checked((long)Math.Round(
                (decimal)capitalCentavos / numeroCuotas,
                0,
                MidpointRounding.AwayFromZero));
        }

        var descuento = PotenciaSegura(1m / (1m + iRegular), numeroCuotas) ?? 0m;
        var cuota = capitalCentavos * iRegular / (1m - descuento);
        return (long)Math.Min(Dinero.MaximoCentavos + 1m, Math.Round(cuota, 0, MidpointRounding.AwayFromZero));
    }

    private static decimal ValorPresente(decimal factorDiario, (decimal Monto, int DiasAcumulados)[] flujos)
    {
        var suma = 0m;
        for (var i = 0; i < flujos.Length; i++)
        {
            var divisor = PotenciaSegura(factorDiario, flujos[i].DiasAcumulados);
            if (divisor is null)
            {
                continue;
            }

            suma += flujos[i].Monto / divisor.Value;
        }

        return suma;
    }

    private static decimal? PotenciaSegura(decimal baseValor, int exponente)
    {
        var resultado = 1m;
        var potencia = baseValor;
        var exp = exponente;

        try
        {
            while (exp > 0)
            {
                if ((exp & 1) == 1)
                {
                    resultado = decimal.Multiply(resultado, potencia);
                }

                exp >>= 1;
                if (exp > 0)
                {
                    potencia = decimal.Multiply(potencia, potencia);
                }
            }

            return resultado;
        }
        catch (OverflowException)
        {
            return null;
        }
    }
}
