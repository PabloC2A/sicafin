using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;

namespace SICAFIN.Dominio.Cobranza;

/// <summary>Opciones de recálculo permitidas por <c>cre_cancelacion_anticipada.recalculo</c>.</summary>
public enum TipoRecalculoPrecancelacion
{
    ReducePlazo,
    ReduceCuota,
}

/// <summary>Cuota resultante tras recalcular la tabla en una precancelación.</summary>
public sealed record CuotaRecalculadaPrecancelacion(
    Guid CuotaId,
    int Numero,
    DateOnly Vencimiento,
    Dinero Capital,
    Dinero Interes,
    Dinero CapitalPagado,
    Dinero InteresPagado,
    EstadoCuotaCredito Estado);

/// <summary>Resultado de simular o ejecutar una precancelación total o parcial sin penalidad.</summary>
public sealed record ResultadoCalculoPrecancelacion(
    bool EsTotal,
    TipoRecalculoPrecancelacion Recalculo,
    Dinero CapitalPendienteAnterior,
    Dinero CapitalAbonado,
    Dinero CapitalPendienteResultante,
    Dinero InteresDevengadoAlCorte,
    Dinero MoraPendiente,
    Dinero Penalidad,
    Dinero TotalAPagar,
    int CuotasPendientesAnteriores,
    int CuotasPendientesResultantes,
    DateOnly NuevaFechaVencimiento,
    IReadOnlyList<CuotaRecalculadaPrecancelacion> CuotasActualizadas);

/// <summary>
/// Registro y reglas de negocio de precancelación total o parcial de crédito
/// (<c>cre_cancelacion_anticipada</c>).
/// La legislación ecuatoriana (COMYF / JPRF) prohíbe cobrar penalidad por precancelación.
/// </summary>
public sealed class CancelacionAnticipada
{
    private CancelacionAnticipada(
        Guid precancelacionId,
        Guid creditoId,
        DateOnly fecha,
        Dinero capitalPagado,
        bool total,
        TipoRecalculoPrecancelacion recalculo)
    {
        PrecancelacionId = precancelacionId;
        CreditoId = creditoId;
        Fecha = fecha;
        CapitalPagado = capitalPagado;
        Total = total;
        Recalculo = recalculo;
    }

    public Guid PrecancelacionId { get; }
    public Guid CreditoId { get; }
    public DateOnly Fecha { get; }
    public Dinero CapitalPagado { get; }
    public bool Total { get; }
    public TipoRecalculoPrecancelacion Recalculo { get; }

    public static Resultado<CancelacionAnticipada> Crear(
        Guid precancelacionId,
        Guid creditoId,
        DateOnly fecha,
        Dinero capitalPagado,
        bool total,
        TipoRecalculoPrecancelacion recalculo)
    {
        if (precancelacionId == Guid.Empty || creditoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-PRECANCEL-ID",
                "La precancelación requiere identificadores válidos de precancelación y crédito.");
        }

        if (fecha == default)
        {
            return Error.Funcional(
                "E-CRE-PRECANCEL-FECHA",
                "La fecha de la precancelación es obligatoria.");
        }

        if (capitalPagado.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-PRECANCEL-CAPITAL",
                "El capital abonado en la precancelación debe ser mayor que cero.");
        }

        return new CancelacionAnticipada(precancelacionId, creditoId, fecha, capitalPagado, total, recalculo);
    }

    /// <summary>
    /// Calcula la liquidación de precancelación total o parcial sin penalidad (<c>Penalidad = 0</c>)
    /// y proyecta el recálculo de cuotas pendientes (<c>REDUCE_PLAZO</c> o <c>REDUCE_CUOTA</c>).
    /// </summary>
    public static Resultado<ResultadoCalculoPrecancelacion> Calcular(
        Dominio.Credito.Credito credito,
        DateOnly fechaCorte,
        bool total,
        TipoRecalculoPrecancelacion recalculo,
        Dinero? abonoCapitalSolicitado,
        IReadOnlyList<CargoCredito> cargosMoraVigentes,
        int baseDiasAnio,
        MetodoAmortizacion? metodoAmortizacion = null)
    {
        ArgumentNullException.ThrowIfNull(credito);
        ArgumentNullException.ThrowIfNull(cargosMoraVigentes);

        if (credito.Estado != EstadoCredito.Vigente)
        {
            return Error.Funcional(
                "E-CRE-ESTADO-PRECANCELACION",
                "Solo un crédito en estado VIGENTE puede simularse o precancelarse.");
        }

        if (baseDiasAnio <= 0)
        {
            return Error.Tecnico(
                "E-REG-BASE-DIAS",
                "El parámetro vigente BASE_DIAS_ANIO debe ser mayor que cero.");
        }

        var cuotasPendientes = credito.Cuotas
            .Where(static c => c.Estado != EstadoCuotaCredito.Pagada)
            .OrderBy(static c => c.Numero)
            .ToArray();

        if (cuotasPendientes.Length == 0 || credito.SaldoCapital.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-SIN-SALDO-PENDIENTE",
                "El crédito no registra capital pendiente para precancelar.");
        }

        if (!Enum.IsDefined(recalculo) || fechaCorte < (credito.FechaDesembolso ?? credito.FechaConcesion))
        {
            return Error.Funcional("E-CRE-PRECANCEL-DATOS", "La fecha de corte o el método de recálculo no son válidos.");
        }

        if (!total && cuotasPendientes.Any(c => c.Vencimiento <= fechaCorte))
        {
            return Error.Funcional("E-CRE-PRECANCEL-VENCIDA", "Regularice las cuotas vencidas antes del abono extraordinario.");
        }

        var capitalPendienteAnterior = credito.SaldoCapital;
        var moraPendienteCentavos = cargosMoraVigentes.Sum(static c => c.SaldoPendiente.Centavos);

        // Interés devengado al corte: interés pendiente en cuotas vencidas a la fecha más interés devengado en curso.
        var interesCuotasVencidas = cuotasPendientes
            .Where(c => c.Vencimiento <= fechaCorte)
            .Sum(static c => c.InteresPendiente.Centavos);
        var interesDevengadoCentavos = checked(interesCuotasVencidas + credito.InteresDevengado.Centavos);

        long capitalAbonadoCentavos;
        if (total)
        {
            capitalAbonadoCentavos = capitalPendienteAnterior.Centavos;
        }
        else
        {
            if (abonoCapitalSolicitado is not { Centavos: > 0 } abono)
            {
                return Error.Funcional(
                    "E-CRE-PRECANCEL-MONTO",
                    "En una precancelación parcial debe indicar un abono a capital mayor que cero.");
            }

            if (abono.Centavos >= capitalPendienteAnterior.Centavos)
            {
                return Error.Funcional(
                    "E-CRE-PRECANCEL-PARCIAL-EXCEDE",
                    "El abono extraordinario iguala o supera el saldo de capital; seleccione precancelación total.");
            }

            capitalAbonadoCentavos = abono.Centavos;
        }

        var capitalRestanteCentavos = checked(capitalPendienteAnterior.Centavos - capitalAbonadoCentavos);
        var totalAPagarCentavos = checked(capitalAbonadoCentavos + interesDevengadoCentavos + moraPendienteCentavos);

        var cuotasActualizadas = new List<CuotaRecalculadaPrecancelacion>(cuotasPendientes.Length);
        DateOnly nuevaFechaVencimiento = credito.FechaVencimiento;
        int cuotasRestantes;

        if (total)
        {
            long interesRestantePorAsignar = interesDevengadoCentavos;
            foreach (var cuota in cuotasPendientes)
            {
                var interesAsignado = Math.Min(cuota.InteresPendiente.Centavos, interesRestantePorAsignar);
                interesRestantePorAsignar -= interesAsignado;

                cuotasActualizadas.Add(new CuotaRecalculadaPrecancelacion(
                    cuota.CuotaId,
                    cuota.Numero,
                    cuota.Vencimiento,
                    cuota.Capital,
                    Dinero.DeCentavos(checked(cuota.InteresPagado.Centavos + interesAsignado)),
                    cuota.Capital,
                    Dinero.DeCentavos(checked(cuota.InteresPagado.Centavos + interesAsignado)),
                    EstadoCuotaCredito.Pagada));
            }

            cuotasRestantes = 0;
        }
        else
        {
            // Precancelación parcial: recalcula cuotas futuras sobre el nuevo saldo de capital.
            var fechaPrimerVencimiento = cuotasPendientes[0].Vencimiento;

            var metodoEfectivo = metodoAmortizacion ?? InferirMetodoAmortizacion(credito.Cuotas);
            var nuevoNumeroCuotas = cuotasPendientes.Length;
            if (recalculo == TipoRecalculoPrecancelacion.ReducePlazo && cuotasPendientes.Length > 1)
            {
                nuevoNumeroCuotas = CalcularNumeroCuotasExacto(
                    credito.CreditoId,
                    metodoEfectivo,
                    cuotasPendientes,
                    Dinero.DeCentavos(capitalRestanteCentavos),
                    credito.TasaNominalAnual,
                    baseDiasAnio,
                    fechaCorte,
                    fechaPrimerVencimiento);
            }

            var tablaRes = TablaAmortizacion.Generar(
                credito.CreditoId,
                metodoEfectivo,
                Dinero.DeCentavos(capitalRestanteCentavos),
                nuevoNumeroCuotas,
                credito.TasaNominalAnual,
                baseDiasAnio,
                fechaCorte,
                fechaPrimerVencimiento,
                retencionesIniciales: null);

            if (tablaRes.EsFallo)
            {
                return tablaRes.Error;
            }

            var nuevasCuotas = tablaRes.Valor.Cuotas;
            for (var i = 0; i < cuotasPendientes.Length; i++)
            {
                var original = cuotasPendientes[i];
                if (i < nuevasCuotas.Count)
                {
                    var nueva = nuevasCuotas[i];
                    cuotasActualizadas.Add(new CuotaRecalculadaPrecancelacion(
                        original.CuotaId,
                        original.Numero,
                        original.Vencimiento,
                        original.CapitalPagado + nueva.Capital,
                        original.InteresPagado + nueva.Interes,
                        original.CapitalPagado,
                        original.InteresPagado,
                        original.CapitalPagado.Centavos > 0 || original.InteresPagado.Centavos > 0
                            ? EstadoCuotaCredito.Parcial
                            : EstadoCuotaCredito.Pendiente));
                    nuevaFechaVencimiento = original.Vencimiento;
                }
                else
                {
                    // Las cuotas retiradas conservan los abonos históricos, sin saldo exigible.
                    cuotasActualizadas.Add(new CuotaRecalculadaPrecancelacion(
                        original.CuotaId,
                        original.Numero,
                        original.Vencimiento,
                        original.CapitalPagado,
                        original.InteresPagado,
                        original.CapitalPagado,
                        original.InteresPagado,
                        EstadoCuotaCredito.Pagada));
                }
            }

            cuotasRestantes = nuevasCuotas.Count;
        }

        return new ResultadoCalculoPrecancelacion(
            total,
            recalculo,
            capitalPendienteAnterior,
            Dinero.DeCentavos(capitalAbonadoCentavos),
            Dinero.DeCentavos(capitalRestanteCentavos),
            Dinero.DeCentavos(interesDevengadoCentavos),
            Dinero.DeCentavos(moraPendienteCentavos),
            Dinero.Cero,
            Dinero.DeCentavos(totalAPagarCentavos),
            cuotasPendientes.Length,
            cuotasRestantes,
            nuevaFechaVencimiento,
            cuotasActualizadas);
    }

    public string RecalculoComoTexto() => Recalculo switch
    {
        TipoRecalculoPrecancelacion.ReducePlazo => "REDUCE_PLAZO",
        TipoRecalculoPrecancelacion.ReduceCuota => "REDUCE_CUOTA",
        _ => throw new InvalidOperationException("Tipo de recálculo no soportado."),
    };

    public static Resultado<TipoRecalculoPrecancelacion> ParsearRecalculo(string? valor) =>
        string.IsNullOrWhiteSpace(valor)
            ? TipoRecalculoPrecancelacion.ReducePlazo
            : (valor.Trim().ToUpperInvariant()) switch
            {
                "REDUCE_PLAZO" => TipoRecalculoPrecancelacion.ReducePlazo,
                "REDUCE_CUOTA" => TipoRecalculoPrecancelacion.ReduceCuota,
                _ => Error.Funcional(
                    "E-CRE-PRECANCEL-RECALCULO",
                    "El tipo de recálculo debe ser REDUCE_PLAZO o REDUCE_CUOTA."),
            };

    private static MetodoAmortizacion InferirMetodoAmortizacion(IReadOnlyList<CuotaCredito> cuotas)
    {
        if (cuotas.Count < 2)
        {
            return MetodoAmortizacion.Frances;
        }

        var ordenadas = cuotas.OrderBy(static c => c.Numero).ToArray();
        var capitalBase = ordenadas[0].Capital.Centavos;
        // En el método alemán el abono a capital de las cuotas no finales es constante (tolerancia ±1 centavo por redondeo).
        var limite = ordenadas.Length > 2 ? ordenadas.Length - 1 : ordenadas.Length;
        for (var i = 1; i < limite; i++)
        {
            if (Math.Abs(ordenadas[i].Capital.Centavos - capitalBase) > 1L)
            {
                return MetodoAmortizacion.Frances;
            }
        }

        return MetodoAmortizacion.Aleman;
    }

    private static int CalcularNumeroCuotasExacto(
        Guid creditoId,
        MetodoAmortizacion metodo,
        CuotaCredito[] cuotasPendientes,
        Dinero capitalRestante,
        Tasa tasaNominalAnual,
        int baseDiasAnio,
        DateOnly fechaCorte,
        DateOnly fechaPrimerVencimiento)
    {
        var maxCuotas = cuotasPendientes.Length - 1;
        if (metodo == MetodoAmortizacion.Aleman)
        {
            var capitalBase = cuotasPendientes[0].Capital.Centavos;
            if (capitalBase > 0)
            {
                var calculadas = (int)Math.Ceiling((decimal)capitalRestante.Centavos / capitalBase);
                return Math.Clamp(calculadas, 1, maxCuotas);
            }
        }

        // Método francés (o respaldo): menor número de cuotas cuya primera cuota no supera la cuota original.
        var cuotaObjetivo = cuotasPendientes[0].TotalCuota.Centavos;
        for (var n = 1; n <= maxCuotas; n++)
        {
            var tabla = TablaAmortizacion.Generar(
                creditoId,
                metodo,
                capitalRestante,
                n,
                tasaNominalAnual,
                baseDiasAnio,
                fechaCorte,
                fechaPrimerVencimiento,
                retencionesIniciales: null);
            if (tabla.EsExito && tabla.Valor.Cuotas.Count > 0 && tabla.Valor.Cuotas[0].TotalCuota.Centavos <= cuotaObjetivo)
            {
                return n;
            }
        }

        return maxCuotas;
    }
}
