using System.Numerics;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Inversiones;

/// <summary>Cuota estimada del cronograma de rendimientos de una inversión.</summary>
public sealed record CuotaRendimientoInversion(
    int NumeroCuota,
    DateOnly FechaPago,
    int DiasPeriodo,
    Dinero RendimientoEstimado);

/// <summary>Resultado de liquidar una inversión vigente o vencida.</summary>
public sealed record LiquidacionInversion(
    Inversion InversionCancelada,
    Dinero ValorNetoLiquidacion);

/// <summary>Resultado de renovar una inversión vigente o vencida hacia una nueva colocación.</summary>
public sealed record RenovacionInversion(
    Inversion InversionAnteriorRenovada,
    Inversion NuevaInversion);

/// <summary>
/// Inversión financiera institucional en una entidad del Sistema Financiero Nacional
/// (<c>tes_inversion</c>).
/// </summary>
public sealed class Inversion
{
    public const string TipoCuentaAhorro = "CUENTA_AHORRO";
    public const string TipoPlazoFijo = "PLAZO_FIJO";

    public const string EstadoVigente = "VIGENTE";
    public const string EstadoVencida = "VENCIDA";
    public const string EstadoRenovada = "RENOVADA";
    public const string EstadoCancelada = "CANCELADA";

    public const string PeriodicidadMensual = "MENSUAL";
    public const string PeriodicidadTrimestral = "TRIMESTRAL";
    public const string PeriodicidadSemestral = "SEMESTRAL";
    public const string PeriodicidadAnual = "ANUAL";
    public const string PeriodicidadAlVencimiento = "AL_VENCIMIENTO";

    public const int BaseDias360 = 360;
    public const int BaseDias365 = 365;
    public const long MontoMaximoCentavos = Dinero.MaximoCentavos;
    public const long TasaMaximaMillonesimas = Tasa.MaximoMillonesimas;

    public const string CodigoErrorDatos = "E-TES-INVERSION-DATOS";
    public const string CodigoErrorEstado = "E-TES-INVERSION-ESTADO";
    public const string CodigoErrorLimitesPrudenciales = "E-TES-INVERSION-LIMITE";

    private const long MillonesimasPorUnidad = 1_000_000L;

    private Inversion(
        Guid inversionId,
        Guid entidadSfnId,
        string tipo,
        Dinero monto,
        Tasa tasa,
        DateOnly apertura,
        DateOnly vencimiento,
        string estado,
        int baseDias,
        string periodicidadPagoInteres,
        Dinero interesDevengado,
        Dinero retencionIr,
        Guid? cuentaContableId,
        Guid? asientoId,
        Guid? resolucionId)
    {
        InversionId = inversionId;
        EntidadSfnId = entidadSfnId;
        Tipo = tipo;
        Monto = monto;
        Tasa = tasa;
        Apertura = apertura;
        Vencimiento = vencimiento;
        Estado = estado;
        BaseDias = baseDias;
        PeriodicidadPagoInteres = periodicidadPagoInteres;
        InteresDevengado = interesDevengado;
        RetencionIr = retencionIr;
        CuentaContableId = cuentaContableId;
        AsientoId = asientoId;
        ResolucionId = resolucionId;
    }

    /// <summary>Identificador único de la inversión (<c>tes_inversion.inversion_id</c>).</summary>
    public Guid InversionId { get; }

    /// <summary>Entidad financiera autorizada donde se coloca la inversión.</summary>
    public Guid EntidadSfnId { get; }

    /// <summary>Tipo de inversión (<c>CUENTA_AHORRO</c> o <c>PLAZO_FIJO</c>).</summary>
    public string Tipo { get; }

    /// <summary>Capital colocado en centavos enteros.</summary>
    public Dinero Monto { get; }

    /// <summary>Tasa nominal anual en millonésimas enteras (<c>50_000</c> = 5 %).</summary>
    public Tasa Tasa { get; }

    /// <summary>Fecha de apertura o constitución.</summary>
    public DateOnly Apertura { get; }

    /// <summary>Fecha de vencimiento pactada.</summary>
    public DateOnly Vencimiento { get; }

    /// <summary>Estado operativo actual (<c>VIGENTE</c>, <c>VENCIDA</c>, <c>RENOVADA</c> o <c>CANCELADA</c>).</summary>
    public string Estado { get; }

    /// <summary>Base anual de días pactada o vigente para el cálculo de rendimiento (<c>360</c> o <c>365</c>).</summary>
    public int BaseDias { get; }

    /// <summary>Periodicidad de pago o liquidación de intereses.</summary>
    public string PeriodicidadPagoInteres { get; }

    /// <summary>Interés acumulado devengado hasta el corte.</summary>
    public Dinero InteresDevengado { get; }

    /// <summary>Retención acumulada del impuesto a la renta sobre rendimientos.</summary>
    public Dinero RetencionIr { get; }

    /// <summary>Cuenta contable de mayor vinculada en <c>con_plan_cuenta</c>.</summary>
    public Guid? CuentaContableId { get; }

    /// <summary>Asiento contable de constitución en <c>con_asiento_contable</c>.</summary>
    public Guid? AsientoId { get; }

    /// <summary>Resolución del órgano directivo que autorizó la inversión (<c>gob_resolucion_organo</c>).</summary>
    public Guid? ResolucionId { get; }

    /// <summary>Plazo total pactado en días calendario entre <see cref="Apertura"/> y <see cref="Vencimiento"/>.</summary>
    public int PlazoDias => Vencimiento.DayNumber - Apertura.DayNumber;

    /// <summary>Constituye una nueva inversión validando todas sus invariantes de negocio y de esquema.</summary>
    public static Resultado<Inversion> Constituir(
        Guid entidadSfnId,
        string tipo,
        Dinero monto,
        Tasa tasa,
        DateOnly apertura,
        DateOnly vencimiento,
        int baseDias,
        string? periodicidadPagoInteres = null,
        Guid? cuentaContableId = null,
        Guid? asientoId = null,
        Guid? resolucionId = null,
        Guid? inversionId = null)
    {
        if (entidadSfnId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La entidad financiera autorizada es obligatoria.");
        }

        if (inversionId == Guid.Empty ||
            cuentaContableId == Guid.Empty ||
            asientoId == Guid.Empty ||
            resolucionId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "Los identificadores vinculados de la inversión deben ser UUID válidos.");
        }

        var tipoRes = NormalizarTipo(tipo);
        if (tipoRes.EsFallo)
        {
            return tipoRes.Error;
        }

        if (monto.Centavos <= 0 || monto.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(CodigoErrorDatos, "El monto de la inversión debe ser positivo y estar dentro del rango permitido.");
        }

        if (tasa.Millonesimas <= 0 || tasa.Millonesimas > TasaMaximaMillonesimas)
        {
            return Error.Funcional(CodigoErrorDatos, "La tasa de la inversión debe ser positiva y válida.");
        }

        if (baseDias is not (BaseDias360 or BaseDias365))
        {
            return Error.Funcional(CodigoErrorDatos, "La base de días de la inversión debe ser 360 o 365.");
        }

        var periodicidadRes = NormalizarPeriodicidad(periodicidadPagoInteres);
        if (periodicidadRes.EsFallo)
        {
            return periodicidadRes.Error;
        }

        if (string.Equals(tipoRes.Valor, TipoPlazoFijo, StringComparison.Ordinal))
        {
            if (vencimiento <= apertura)
            {
                return Error.Funcional(
                    CodigoErrorDatos,
                    "En una inversión a plazo fijo la fecha de vencimiento debe ser posterior a la apertura.");
            }
        }
        else if (vencimiento < apertura)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La fecha de vencimiento no puede ser anterior a la fecha de apertura.");
        }

        return new Inversion(
            inversionId ?? Guid.CreateVersion7(),
            entidadSfnId,
            tipoRes.Valor,
            monto,
            tasa,
            apertura,
            vencimiento,
            EstadoVigente,
            baseDias,
            periodicidadRes.Valor,
            Dinero.Cero,
            Dinero.Cero,
            cuentaContableId,
            asientoId,
            resolucionId);
    }

    /// <summary>Constituye una nueva inversión a partir del plazo pactado en días.</summary>
    public static Resultado<Inversion> ConstituirConPlazo(
        Guid entidadSfnId,
        string tipo,
        Dinero monto,
        Tasa tasa,
        DateOnly apertura,
        int plazoDias,
        int baseDias,
        string? periodicidadPagoInteres = null,
        Guid? cuentaContableId = null,
        Guid? asientoId = null,
        Guid? resolucionId = null,
        Guid? inversionId = null)
    {
        if (plazoDias < 0 || plazoDias > DateOnly.MaxValue.DayNumber - apertura.DayNumber)
        {
            return Error.Funcional(CodigoErrorDatos, "El plazo en días de la inversión debe ser no negativo y producir una fecha válida.");
        }

        return Constituir(
            entidadSfnId,
            tipo,
            monto,
            tasa,
            apertura,
            apertura.AddDays(plazoDias),
            baseDias,
            periodicidadPagoInteres,
            cuentaContableId,
            asientoId,
            resolucionId,
            inversionId);
    }

    /// <summary>Reconstruye una inversión persistida desde almacenamiento confiable.</summary>
    public static Inversion Reconstruir(
        Guid inversionId,
        Guid entidadSfnId,
        string tipo,
        Dinero monto,
        Tasa tasa,
        DateOnly apertura,
        DateOnly vencimiento,
        string estado,
        int baseDias,
        string periodicidadPagoInteres,
        Dinero interesDevengado,
        Dinero retencionIr,
        Guid? cuentaContableId,
        Guid? asientoId,
        Guid? resolucionId) =>
        new(
            inversionId,
            entidadSfnId,
            tipo,
            monto,
            tasa,
            apertura,
            vencimiento,
            estado,
            baseDias,
            periodicidadPagoInteres,
            interesDevengado,
            retencionIr,
            cuentaContableId,
            asientoId,
            resolucionId);

    /// <summary>
    /// Evalúa límites prudenciales parametrizados externamente (tope de activos y concentración
    /// máxima por entidad financiera) sin constantes fijas en dominio.
    /// </summary>
    public static Resultado ValidarLimitesPrudenciales(
        Dinero montoInversion,
        Dinero totalInversionesVigentesActuales,
        Dinero? topeActivos = null,
        Dinero? totalEnEntidadActual = null,
        Dinero? activosTotalesReferencia = null,
        Tasa? pctMaxConcentracionEntidad = null)
    {
        if (montoInversion.Centavos <= 0 || totalInversionesVigentesActuales.Centavos < 0)
        {
            return Error.Funcional(CodigoErrorDatos, "Los montos para evaluar límites prudenciales no son válidos.");
        }

        if (topeActivos is { } tope && tope.Centavos > 0)
        {
            var proyectado = checked(totalInversionesVigentesActuales.Centavos + montoInversion.Centavos);
            if (proyectado > tope.Centavos)
            {
                return Error.Funcional(
                    CodigoErrorLimitesPrudenciales,
                    $"La colocación supera el tope prudencial de activos vigente ({tope} USD).");
            }
        }

        if (pctMaxConcentracionEntidad is { } pctMax &&
            pctMax.Millonesimas > 0 &&
            activosTotalesReferencia is { } baseActivos &&
            baseActivos.Centavos > 0)
        {
            var limiteEntidad = baseActivos.AplicarTasa(pctMax);
            var saldoEntidadProyectado = checked((totalEnEntidadActual?.Centavos ?? 0L) + montoInversion.Centavos);
            if (saldoEntidadProyectado > limiteEntidad.Centavos)
            {
                return Error.Funcional(
                    CodigoErrorLimitesPrudenciales,
                    $"La colocación excede el límite prudencial de concentración por entidad financiera ({limiteEntidad} USD).");
            }
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Calcula el rendimiento simple exacto para <paramref name="dias"/> usando
    /// <c>capital × tasa × días ÷ base_dias</c> con redondeo <see cref="MidpointRounding.AwayFromZero"/>
    ///
    /// </summary>
    public Resultado<Dinero> CalcularRendimiento(int dias)
    {
        if (dias < 0)
        {
            return Error.Funcional(CodigoErrorDatos, "Los días para calcular rendimiento no pueden ser negativos.");
        }

        if (dias == 0 || Monto.Centavos == 0 || Tasa.Millonesimas == 0)
        {
            return Dinero.Cero;
        }

        var numerador = BigInteger.Abs(new BigInteger(Monto.Centavos)) * Tasa.Millonesimas * dias;
        var denominador = new BigInteger(MillonesimasPorUnidad) * BaseDias;
        var (cociente, residuo) = BigInteger.DivRem(numerador, denominador);
        if ((residuo << 1) >= denominador)
        {
            cociente += BigInteger.One;
        }

        return Dinero.DeCentavos(checked((long)cociente));
    }

    /// <summary>Calcula el rendimiento simple proyectado para todo el plazo de la inversión.</summary>
    public Dinero CalcularRendimientoTotal() => CalcularRendimiento(PlazoDias).Valor;

    /// <summary>Construye el cronograma estimado de pago de rendimientos según <see cref="PeriodicidadPagoInteres"/>.</summary>
    public IReadOnlyList<CuotaRendimientoInversion> GenerarCronogramaRendimiento()
    {
        var mesesPorPeriodo = PeriodicidadPagoInteres switch
        {
            PeriodicidadMensual => 1,
            PeriodicidadTrimestral => 3,
            PeriodicidadSemestral => 6,
            PeriodicidadAnual => 12,
            _ => 0,
        };

        if (mesesPorPeriodo == 0 || PlazoDias == 0)
        {
            return [new CuotaRendimientoInversion(1, Vencimiento, PlazoDias, CalcularRendimientoTotal())];
        }

        var cuotas = new List<CuotaRendimientoInversion>();
        var fechaAnterior = Apertura;
        var indice = 1;
        while (fechaAnterior < Vencimiento)
        {
            var siguiente = Apertura.AddMonths(mesesPorPeriodo * indice);
            if (siguiente > Vencimiento)
            {
                siguiente = Vencimiento;
            }

            var diasPeriodo = siguiente.DayNumber - fechaAnterior.DayNumber;
            var rendimiento = CalcularRendimiento(diasPeriodo).Valor;
            cuotas.Add(new CuotaRendimientoInversion(indice, siguiente, diasPeriodo, rendimiento));

            fechaAnterior = siguiente;
            indice++;
        }

        return cuotas;
    }

    /// <summary>Registra el devengo de intereses por un tramo de días y su retención IR opcional.</summary>
    public Resultado<Inversion> DevengarInteres(int dias, Tasa? tasaRetencionIr = null)
    {
        if (!string.Equals(Estado, EstadoVigente, StringComparison.Ordinal))
        {
            return Error.Funcional(CodigoErrorEstado, "Solo se pueden devengar intereses sobre inversiones vigentes.");
        }

        if (dias <= 0)
        {
            return Error.Funcional(CodigoErrorDatos, "Los días a devengar deben ser mayores a cero.");
        }

        if (tasaRetencionIr is { } tasaIr && (tasaIr.Millonesimas < 0 || tasaIr.Millonesimas > MillonesimasPorUnidad))
        {
            return Error.Funcional(CodigoErrorDatos, "La tasa de retención de impuesto a la renta no es válida.");
        }

        var interesPeriodo = CalcularRendimiento(dias);
        if (interesPeriodo.EsFallo)
        {
            return interesPeriodo.Error;
        }

        var nuevoDevengado = InteresDevengado.Sumar(interesPeriodo.Valor);
        if (nuevoDevengado.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(CodigoErrorDatos, "El interés devengado excede el máximo permitido.");
        }

        var retencionPeriodo = tasaRetencionIr is { } ret
            ? interesPeriodo.Valor.AplicarTasa(ret)
            : Dinero.Cero;
        var nuevaRetencion = RetencionIr.Sumar(retencionPeriodo);

        return new Inversion(
            InversionId,
            EntidadSfnId,
            Tipo,
            Monto,
            Tasa,
            Apertura,
            Vencimiento,
            Estado,
            BaseDias,
            PeriodicidadPagoInteres,
            nuevoDevengado,
            nuevaRetencion,
            CuentaContableId,
            AsientoId,
            ResolucionId);
    }

    /// <summary>Marca la inversión como vencida cuando alcanza su fecha de vencimiento.</summary>
    public Resultado<Inversion> MarcarVencida(DateOnly fechaActual)
    {
        if (!string.Equals(Estado, EstadoVigente, StringComparison.Ordinal))
        {
            return Error.Funcional(CodigoErrorEstado, "Solo una inversión vigente puede pasar a estado vencida.");
        }

        if (fechaActual < Vencimiento)
        {
            return Error.Funcional(CodigoErrorEstado, "La inversión aún no alcanza su fecha de vencimiento.");
        }

        return new Inversion(
            InversionId,
            EntidadSfnId,
            Tipo,
            Monto,
            Tasa,
            Apertura,
            Vencimiento,
            EstadoVencida,
            BaseDias,
            PeriodicidadPagoInteres,
            InteresDevengado,
            RetencionIr,
            CuentaContableId,
            AsientoId,
            ResolucionId);
    }

    /// <summary>Liquida y cancela una inversión vigente o vencida devolviendo el valor neto a percibir.</summary>
    public Resultado<LiquidacionInversion> Liquidar(Dinero? interesFinal = null, Dinero? retencionIrFinal = null)
    {
        if (Estado is not (EstadoVigente or EstadoVencida))
        {
            return Error.Funcional(CodigoErrorEstado, "Solo se pueden liquidar inversiones en estado vigente o vencida.");
        }

        var interesTotal = interesFinal ?? InteresDevengado;
        var retencionTotal = retencionIrFinal ?? RetencionIr;
        if (interesTotal.Centavos < 0 || retencionTotal.Centavos < 0 || retencionTotal > interesTotal)
        {
            return Error.Funcional(CodigoErrorDatos, "Los valores de interés y retención para la liquidación no son válidos.");
        }

        var cancelada = new Inversion(
            InversionId,
            EntidadSfnId,
            Tipo,
            Monto,
            Tasa,
            Apertura,
            Vencimiento,
            EstadoCancelada,
            BaseDias,
            PeriodicidadPagoInteres,
            interesTotal,
            retencionTotal,
            CuentaContableId,
            AsientoId,
            ResolucionId);

        var valorNeto = Monto.Sumar(interesTotal).Restar(retencionTotal);
        return new LiquidacionInversion(cancelada, valorNeto);
    }

    /// <summary>Renueva la inversión actual cerrándola como <c>RENOVADA</c> y constituyendo la nueva colocación.</summary>
    public Resultado<RenovacionInversion> Renovar(
        DateOnly nuevaApertura,
        DateOnly nuevoVencimiento,
        Tasa? nuevaTasa = null,
        int? nuevaBaseDias = null,
        Dinero? nuevoMonto = null,
        string? nuevaPeriodicidad = null,
        Guid? nuevaResolucionId = null,
        Guid? nuevaCuentaContableId = null,
        Guid? nuevoAsientoId = null)
    {
        if (Estado is not (EstadoVigente or EstadoVencida))
        {
            return Error.Funcional(CodigoErrorEstado, "Solo se pueden renovar inversiones en estado vigente o vencida.");
        }

        if (nuevaApertura < Apertura)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha de apertura de la renovación no puede preceder a la inversión original.");
        }

        var nuevaRes = Constituir(
            EntidadSfnId,
            Tipo,
            nuevoMonto ?? Monto,
            nuevaTasa ?? Tasa,
            nuevaApertura,
            nuevoVencimiento,
            nuevaBaseDias ?? BaseDias,
            nuevaPeriodicidad ?? PeriodicidadPagoInteres,
            nuevaCuentaContableId ?? CuentaContableId,
            nuevoAsientoId,
            nuevaResolucionId ?? ResolucionId);

        if (nuevaRes.EsFallo)
        {
            return nuevaRes.Error;
        }

        var renovada = new Inversion(
            InversionId,
            EntidadSfnId,
            Tipo,
            Monto,
            Tasa,
            Apertura,
            Vencimiento,
            EstadoRenovada,
            BaseDias,
            PeriodicidadPagoInteres,
            InteresDevengado,
            RetencionIr,
            CuentaContableId,
            AsientoId,
            ResolucionId);

        return new RenovacionInversion(renovada, nuevaRes.Valor);
    }

    /// <summary>Vincula el asiento contable aprobado a la inversión manteniendo sus demás atributos inmutables.</summary>
    public Resultado<Inversion> VincularAsiento(Guid asientoId)
    {
        if (AsientoId.HasValue)
        {
            return Error.Funcional(CodigoErrorEstado, "La inversión ya tiene un asiento vinculado.");
        }

        if (asientoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del asiento contable no es válido.");
        }

        return new Inversion(
            InversionId,
            EntidadSfnId,
            Tipo,
            Monto,
            Tasa,
            Apertura,
            Vencimiento,
            Estado,
            BaseDias,
            PeriodicidadPagoInteres,
            InteresDevengado,
            RetencionIr,
            CuentaContableId,
            asientoId,
            ResolucionId);
    }

    private static Resultado<string> NormalizarTipo(string? tipo) =>
        tipo?.Trim().ToUpperInvariant() switch
        {
            TipoCuentaAhorro => TipoCuentaAhorro,
            TipoPlazoFijo => TipoPlazoFijo,
            _ => Error.Funcional(
                CodigoErrorDatos,
                "El tipo de inversión debe ser CUENTA_AHORRO o PLAZO_FIJO."),
        };

    private static Resultado<string> NormalizarPeriodicidad(string? periodicidad) =>
        string.IsNullOrWhiteSpace(periodicidad)
            ? PeriodicidadAlVencimiento
            : periodicidad.Trim().ToUpperInvariant() switch
            {
                PeriodicidadMensual => PeriodicidadMensual,
                PeriodicidadTrimestral => PeriodicidadTrimestral,
                PeriodicidadSemestral => PeriodicidadSemestral,
                PeriodicidadAnual => PeriodicidadAnual,
                PeriodicidadAlVencimiento => PeriodicidadAlVencimiento,
                _ => Error.Funcional(
                    CodigoErrorDatos,
                    "La periodicidad de pago de intereses debe ser MENSUAL, TRIMESTRAL, SEMESTRAL, ANUAL o AL_VENCIMIENTO."),
            };
}
