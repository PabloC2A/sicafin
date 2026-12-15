using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Supervision;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;


namespace SICAFIN.Aplicacion.Comun;

/// <summary>Solicitud interna para compensar los efectos operativos de una transacción revertida.</summary>
public sealed record SolicitudCompensacionReverso(
    Guid TransaccionOriginalId,
    Guid TransaccionReversoId,
    DateOnly FechaOperativa,
    Guid? CargoSocioId = null);

/// <summary>Resumen verificable de las compensaciones aplicadas al revertir una transacción.</summary>
public sealed record ResultadoCompensacionReverso(
    Guid TransaccionOriginalId,
    Guid TransaccionReversoId,
    string TipoCompensacion,
    int MovimientosAhorroCompensados,
    IReadOnlyList<Guid> MovimientosCompensacionIds,
    int CuotasRestauradas,
    Guid? CreditoRestauradoId,
    string? EstadoCreditoResultante,
    Guid? CargoRestauradoId,
    long? SaldoCargoResultanteCentavos);

/// <summary>
/// Secuencia común Compensar los efectos de una transacción revertida:
/// deshace sin borrado físico los movimientos de ahorro, la imputación de pagos de crédito o el cobro
/// de cargos al socio dentro de la unidad de trabajo del reverso.
/// </summary>
public sealed class CompensarReverso
{
    /// <summary>Código funcional cuando se intenta revertir un desembolso por el flujo de reverso.</summary>
    public const string CodigoDesembolsoRequiereAnulacion = "E-TES-REVERSO-DESEMBOLSO";

    private const string CodigoTipoDesembolso = "DESEMB";
    private const string CodigoTipoAnulacion = "ANULACION";
    private const string CodigoTipoPagoCredito = "PAGO_CRE";
    private const string CodigoTipoCuotaSocio = "CUOTA_SOCIO";
    private const string CodigoTipoMulta = "MULTA";

    private readonly IReversoOperacionRepositorio _repositorio;
    private readonly ITraductorErrores _traductor;

    /// <summary>Inicializa la secuencia común de compensación de reversos.</summary>
    public CompensarReverso(
        IReversoOperacionRepositorio repositorio,
        ITraductorErrores traductor)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(traductor);

        _repositorio = repositorio;
        _traductor = traductor;
    }

    /// <summary>
    /// Compensa los efectos operativos de <paramref name="solicitud"/> dentro de la transacción
    /// <c>BEGIN IMMEDIATE</c> abierta por el llamador, sin confirmar ni revertir la transacción.
    /// </summary>
    public async Task<Resultado<ResultadoCompensacionReverso>> EjecutarEnTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudCompensacionReverso solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(solicitud);

        if (solicitud.TransaccionOriginalId == Guid.Empty || solicitud.TransaccionReversoId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Indique los identificadores válidos de la transacción original y de su reverso.");
        }

        try
        {
            var original = await _repositorio
                .ObtenerTransaccionParaReverso(tx, solicitud.TransaccionOriginalId, ct)
                .ConfigureAwait(false);
            if (original is null)
            {
                return Error.Funcional(
                    CodigosError.PersistenciaReferencia,
                    "La transacción original indicada no existe.");
            }

            if (string.Equals(original.CodigoTipo, CodigoTipoDesembolso, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Funcional(
                    CodigoDesembolsoRequiereAnulacion,
                    "Un desembolso no se revierte por este camino; corríjalo mediante la anulación de desembolso.");
            }

            if (string.Equals(original.CodigoTipo, CodigoTipoAnulacion, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Funcional(
                    CodigoDesembolsoRequiereAnulacion,
                    "Una anulación de desembolso no admite reverso operativo.");
            }

            var movimientosAhorro = await _repositorio
                .ListarMovimientosAhorroDeTransaccion(tx, original.TransaccionId, ct)
                .ConfigureAwait(false);
            var movimientosAportacion = await _repositorio
                .ListarMovimientosAportacionDeTransaccion(tx, original.TransaccionId, ct)
                .ConfigureAwait(false);
            var movimientosFondo = await _repositorio
                .ListarMovimientosFondoDeTransaccion(tx, original.TransaccionId, ct)
                .ConfigureAwait(false);
            var aplicacionesRecaudacion = await _repositorio
                .ListarAplicacionesRecaudacionDeTransaccion(tx, original.TransaccionId, ct)
                .ConfigureAwait(false);
            var pagoCredito = await _repositorio
                .ObtenerPagoCreditoPorTransaccion(tx, original.TransaccionId, ct)
                .ConfigureAwait(false);
            if (pagoCredito is not null ||
                string.Equals(original.CodigoTipo, CodigoTipoPagoCredito, StringComparison.OrdinalIgnoreCase))
            {
                if (pagoCredito is null)
                {
                    return Error.Funcional(
                        "E-CRE-PAGO-NO-ENCONTRADO",
                        "No se encontró el registro de pago de crédito asociado a la transacción a revertir.");
                }

                var fuentes = await _repositorio
                    .ListarFuentesPagoCredito(tx, pagoCredito.PagoId, ct)
                    .ConfigureAwait(false);
                if (fuentes.Count > 0)
                {
                    var concilFuentes = ConciliacionCobro.Validar(
                        pagoCredito.ValorPagoCentavos,
                        fuentes.Select(static f => f.ValorCentavos));
                    var totalAhorroFuentes = fuentes
                        .Where(static f => string.Equals(f.TipoFuente, "CUENTA_AHORRO", StringComparison.OrdinalIgnoreCase))
                        .Sum(static f => f.ValorCentavos);
                    var concilAhorro = totalAhorroFuentes == 0 && movimientosAhorro.Count == 0
                        ? Resultado.Exito()
                        : ConciliacionCobro.Validar(
                            totalAhorroFuentes,
                            movimientosAhorro.Select(static m => m.Naturaleza == "D" ? m.ValorCentavos : -1L));
                    var totalApoFuentes = fuentes
                        .Where(static f => string.Equals(f.TipoFuente, "CERTIFICADO_APORTACION", StringComparison.OrdinalIgnoreCase))
                        .Sum(static f => f.ValorCentavos);
                    var concilApo = totalApoFuentes == 0 && movimientosAportacion.Count == 0
                        ? Resultado.Exito()
                        : ConciliacionCobro.Validar(
                            totalApoFuentes,
                            movimientosAportacion.Select(static m => m.Naturaleza == "D" ? m.ValorCentavos : -1L));
                    if (concilFuentes.EsFallo || concilAhorro.EsFallo || concilApo.EsFallo || pagoCredito.ValorPagoCentavos != original.ValorCentavos)
                    {
                        return Error.Funcional("E-CRE-FONDEO", "Los movimientos auxiliares no concilian con las fuentes del pago de crédito.");
                    }
                }
                else if (movimientosAhorro.Count > 0)
                {
                    var fondeo = ConciliacionCobro.Validar(pagoCredito.ValorPagoCentavos,
                        movimientosAhorro.Select(static m => m.Naturaleza == "D" ? m.ValorCentavos : -1L));
                    if (fondeo.EsFallo || pagoCredito.ValorPagoCentavos != original.ValorCentavos || original.AfectaEfectivo)
                    {
                        return Error.Funcional("E-CRE-FONDEO", "El débito de ahorro no concilia con el pago de crédito.");
                    }
                }

                var credito = await CompensarPagoCreditoAsync(tx, original, solicitud, pagoCredito, ct).ConfigureAwait(false);
                if (credito.EsFallo)
                {
                    return credito.Error;
                }

                var idsComp = new List<Guid>();
                var movsAhoComp = 0;
                if (movimientosAhorro.Count > 0)
                {
                    var ahorro = await CompensarAhorroAsync(tx, original, solicitud, movimientosAhorro, ct).ConfigureAwait(false);
                    if (ahorro.EsFallo)
                    {
                        return ahorro.Error;
                    }

                    movsAhoComp = ahorro.Valor.MovimientosAhorroCompensados;
                    idsComp.AddRange(ahorro.Valor.MovimientosCompensacionIds);
                }

                if (movimientosAportacion.Count > 0)
                {
                    var apo = await CompensarAportacionesAsync(tx, solicitud, movimientosAportacion, ct).ConfigureAwait(false);
                    if (apo.EsFallo)
                    {
                        return apo.Error;
                    }

                    idsComp.AddRange(apo.Valor);
                }

                return credito.Valor with
                {
                    MovimientosAhorroCompensados = movsAhoComp,
                    MovimientosCompensacionIds = idsComp,
                };
            }

            if (aplicacionesRecaudacion.Count > 0)
            {
                var totalAplicaciones = aplicacionesRecaudacion.Sum(static a => a.ValorCentavos);
                var ahorroAplicado = aplicacionesRecaudacion
                    .Where(static a => string.Equals(a.TipoDestino, "AHORRO", StringComparison.OrdinalIgnoreCase))
                    .Sum(static a => a.ValorCentavos);
                var apoAplicado = aplicacionesRecaudacion
                    .Where(static a => string.Equals(a.TipoDestino, "APORTACION_PATRIMONIAL", StringComparison.OrdinalIgnoreCase))
                    .Sum(static a => a.ValorCentavos);
                var fondoAplicado = aplicacionesRecaudacion
                    .Where(static a => string.Equals(a.TipoDestino, "FONDO_INSTITUCIONAL", StringComparison.OrdinalIgnoreCase))
                    .Sum(static a => a.ValorCentavos);

                var ahorroMovs = movimientosAhorro
                    .Where(static m => string.Equals(m.Naturaleza, "C", StringComparison.OrdinalIgnoreCase))
                    .Sum(static m => m.ValorCentavos);
                var apoMovs = movimientosAportacion
                    .Where(static m => string.Equals(m.Naturaleza, "C", StringComparison.OrdinalIgnoreCase))
                    .Sum(static m => m.ValorCentavos);
                var fondoMovs = movimientosFondo
                    .Where(static m => string.Equals(m.Naturaleza, "C", StringComparison.OrdinalIgnoreCase))
                    .Sum(static m => m.ValorCentavos);

                if (totalAplicaciones != original.ValorCentavos
                    || ahorroAplicado != ahorroMovs
                    || apoAplicado != apoMovs
                    || fondoAplicado != fondoMovs)
                {
                    return Error.Funcional(
                        "E-REC-COMPENSACION",
                        "Las aplicaciones de recaudación compuesta no concilian con los movimientos auxiliares registrados.");
                }
            }

            if (movimientosAhorro.Count > 0 || movimientosAportacion.Count > 0 || movimientosFondo.Count > 0)
            {
                var idsComp = new List<Guid>(movimientosAhorro.Count + movimientosAportacion.Count + movimientosFondo.Count);
                var movsAhoComp = 0;

                if (movimientosAhorro.Count > 0)
                {
                    var ahorro = await CompensarAhorroAsync(tx, original, solicitud, movimientosAhorro, ct).ConfigureAwait(false);
                    if (ahorro.EsFallo)
                    {
                        return ahorro.Error;
                    }

                    movsAhoComp = ahorro.Valor.MovimientosAhorroCompensados;
                    idsComp.AddRange(ahorro.Valor.MovimientosCompensacionIds);
                }

                if (movimientosAportacion.Count > 0)
                {
                    var apo = await CompensarAportacionesAsync(tx, solicitud, movimientosAportacion, ct).ConfigureAwait(false);
                    if (apo.EsFallo)
                    {
                        return apo.Error;
                    }

                    idsComp.AddRange(apo.Valor);
                }

                if (movimientosFondo.Count > 0)
                {
                    var fon = await CompensarFondosAsync(tx, solicitud, movimientosFondo, ct).ConfigureAwait(false);
                    if (fon.EsFallo)
                    {
                        return fon.Error;
                    }

                    idsComp.AddRange(fon.Valor);
                }

                var librosAfectados = (movimientosAhorro.Count > 0 ? 1 : 0)
                    + (movimientosAportacion.Count > 0 ? 1 : 0)
                    + (movimientosFondo.Count > 0 ? 1 : 0);
                var tipoCompensacion = aplicacionesRecaudacion.Count > 0
                    ? "RECAUDACION_COMPUESTA"
                    : librosAfectados > 1
                        ? "MIXTA"
                        : movimientosAhorro.Count > 0
                            ? "AHORRO"
                            : movimientosAportacion.Count > 0
                                ? "APORTACION"
                                : "FONDO_INSTITUCIONAL";

                return new ResultadoCompensacionReverso(
                    original.TransaccionId,
                    solicitud.TransaccionReversoId,
                    tipoCompensacion,
                    MovimientosAhorroCompensados: movsAhoComp,
                    MovimientosCompensacionIds: idsComp,
                    CuotasRestauradas: 0,
                    CreditoRestauradoId: null,
                    EstadoCreditoResultante: null,
                    CargoRestauradoId: null,
                    SaldoCargoResultanteCentavos: null);
            }

            if (string.Equals(original.CodigoTipo, CodigoTipoCuotaSocio, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(original.CodigoTipo, CodigoTipoMulta, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(original.ModuloTipo, "PER", StringComparison.OrdinalIgnoreCase))
            {
                return await CompensarCobroCargoAsync(tx, original, solicitud, ct)
                    .ConfigureAwait(false);
            }

            return new ResultadoCompensacionReverso(
                original.TransaccionId,
                solicitud.TransaccionReversoId,
                "SIN_EFECTO_AUXILIAR",
                MovimientosAhorroCompensados: 0,
                MovimientosCompensacionIds: [],
                CuotasRestauradas: 0,
                CreditoRestauradoId: null,
                EstadoCreditoResultante: null,
                CargoRestauradoId: null,
                SaldoCargoResultanteCentavos: null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return _traductor.Traducir(ex);
        }
    }

    private async Task<Resultado<IReadOnlyList<Guid>>> CompensarAportacionesAsync(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudCompensacionReverso solicitud,
        IReadOnlyList<MovimientoAportacionOriginalDatos> movimientos,
        CancellationToken ct)
    {
        var idsCompensacion = new List<Guid>(movimientos.Count);
        var capitalPorCuenta = new Dictionary<Guid, long>();

        foreach (var mov in movimientos)
        {
            if (string.Equals(mov.EstadoCuenta, "LIQUIDADA", StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-APO-CUENTA-LIQUIDADA",
                    "No se puede compensar la aportación porque la cuenta patrimonial ya está liquidada.");
            }

            if (!capitalPorCuenta.TryGetValue(mov.CuentaAportacionId, out var capitalActual))
            {
                capitalActual = mov.CapitalAportadoActualCentavos;
            }

            var naturalezaContraria = string.Equals(mov.Naturaleza, "C", StringComparison.Ordinal) ? "D" : "C";
            var delta = string.Equals(naturalezaContraria, "C", StringComparison.Ordinal)
                ? mov.ValorCentavos
                : -mov.ValorCentavos;
            var nuevoCapital = checked(capitalActual + delta);
            if (nuevoCapital < 0 || nuevoCapital > Dinero.MaximoCentavos)
            {
                return Error.Funcional(
                    "E-APO-SALDO-INSUFICIENTE",
                    "El capital de aportaciones disponible es insuficiente para compensar el reverso.");
            }

            var nuevosCertificados = checked((int)(nuevoCapital / mov.ValorNominalCentavos));
            var nuevoRemanente = nuevoCapital % mov.ValorNominalCentavos;
            var movCompId = Guid.CreateVersion7();

            await _repositorio.RegistrarCompensacionAportacion(
                tx,
                movCompId,
                solicitud.TransaccionReversoId,
                mov.MovimientoId,
                mov.CuentaAportacionId,
                mov.VersionProductoId,
                naturalezaContraria,
                mov.ValorCentavos,
                nuevoCapital,
                nuevosCertificados,
                nuevoRemanente,
                solicitud.FechaOperativa,
                ct).ConfigureAwait(false);

            capitalPorCuenta[mov.CuentaAportacionId] = nuevoCapital;
            idsCompensacion.Add(movCompId);
        }

        return idsCompensacion;
    }

    private async Task<Resultado<IReadOnlyList<Guid>>> CompensarFondosAsync(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudCompensacionReverso solicitud,
        IReadOnlyList<MovimientoFondoOriginalDatos> movimientos,
        CancellationToken ct)
    {
        var idsCompensacion = new List<Guid>(movimientos.Count);
        var saldoPorFondo = new Dictionary<Guid, long>();

        foreach (var mov in movimientos)
        {
            if (!saldoPorFondo.TryGetValue(mov.FondoId, out var saldoActual))
            {
                saldoActual = mov.SaldoDisponibleFondoCentavos;
            }

            var naturalezaContraria = string.Equals(mov.Naturaleza, "C", StringComparison.Ordinal) ? "D" : "C";
            var delta = string.Equals(naturalezaContraria, "C", StringComparison.Ordinal)
                ? mov.ValorCentavos
                : -mov.ValorCentavos;
            var nuevoSaldo = checked(saldoActual + delta);
            if (nuevoSaldo < 0 || nuevoSaldo > Dinero.MaximoCentavos)
            {
                return Error.Funcional(
                    "E-FON-SALDO-INSUFICIENTE",
                    "El saldo del fondo institucional es insuficiente para compensar el reverso.");
            }

            var movCompId = Guid.CreateVersion7();
            await _repositorio.RegistrarCompensacionFondo(
                tx,
                movCompId,
                solicitud.TransaccionReversoId,
                mov.FondoId,
                mov.SocioId,
                naturalezaContraria,
                mov.ValorCentavos,
                nuevoSaldo,
                solicitud.FechaOperativa,
                ct).ConfigureAwait(false);

            saldoPorFondo[mov.FondoId] = nuevoSaldo;
            idsCompensacion.Add(movCompId);
        }

        return idsCompensacion;
    }

    private async Task<Resultado<ResultadoCompensacionReverso>> CompensarAhorroAsync(
        ITransaccionUnidadDeTrabajo tx,
        TransaccionParaReversoDatos original,
        SolicitudCompensacionReverso solicitud,
        IReadOnlyList<MovimientoAhorroOriginalDatos> movimientos,
        CancellationToken ct)
    {
        var idsCompensacion = new List<Guid>(movimientos.Count);

        foreach (var mov in movimientos)
        {
            if (string.Equals(mov.EstadoCuenta, "CANCELADA", StringComparison.Ordinal))
            {
                return Error.Funcional(
                    CodigosError.Aho007,
                    "No se puede compensar el movimiento porque la cuenta de ahorro está cancelada.");
            }

            var naturalezaContraria = string.Equals(mov.Naturaleza, "C", StringComparison.Ordinal) ? "D" : "C";
            var delta = string.Equals(naturalezaContraria, "C", StringComparison.Ordinal)
                ? mov.ValorCentavos
                : -mov.ValorCentavos;

            var saldoActualCuenta = await _repositorio
                .ObtenerSaldoActualCuenta(tx, mov.CuentaAhorroId, mov.VersionProductoId, ct)
                .ConfigureAwait(false);
            var nuevoSaldoCuenta = checked(saldoActualCuenta + delta);

            if (nuevoSaldoCuenta < 0)
            {
                return Error.Funcional(
                    CodigosError.Aho004,
                    "El saldo de la cuenta de ahorro es insuficiente para compensar el movimiento original.");
            }

            if (delta < 0)
            {
                var saldoMinimo = mov.SaldoMinimoContratoCentavos;
                var pisoProtegido = checked(mov.SaldoBloqueadoCuentaCentavos + saldoMinimo);
                if (nuevoSaldoCuenta < pisoProtegido)
                {
                    return Error.Funcional(
                        CodigosError.Aho004,
                        "El reverso no puede dejar la cuenta por debajo del saldo bloqueado y saldo mínimo vigente.");
                }
            }

            var secuencia = await _repositorio
                .ObtenerSiguienteSecuenciaMovimiento(tx, mov.CuentaAhorroId, ct)
                .ConfigureAwait(false);
            var nuevoMovimientoId = Guid.CreateVersion7();

            await _repositorio
                .RegistrarMovimientoAhorroYActualizarSaldos(
                    tx,
                    nuevoMovimientoId,
                    solicitud.TransaccionReversoId,
                    mov.CuentaAhorroId,
                    mov.VersionProductoId,
                    naturalezaContraria,
                    mov.ValorCentavos,
                    nuevoSaldoCuenta,
                    delta,
                    solicitud.FechaOperativa,
                    secuencia,
                    revierteMovimientoId: mov.MovimientoId,
                    ct)
                .ConfigureAwait(false);

            idsCompensacion.Add(nuevoMovimientoId);
        }

        return new ResultadoCompensacionReverso(
            original.TransaccionId,
            solicitud.TransaccionReversoId,
            "AHORRO",
            MovimientosAhorroCompensados: idsCompensacion.Count,
            MovimientosCompensacionIds: idsCompensacion,
            CuotasRestauradas: 0,
            CreditoRestauradoId: null,
            EstadoCreditoResultante: null,
            CargoRestauradoId: null,
            SaldoCargoResultanteCentavos: null);
    }

    private async Task<Resultado<ResultadoCompensacionReverso>> CompensarPagoCreditoAsync(
        ITransaccionUnidadDeTrabajo tx,
        TransaccionParaReversoDatos original,
        SolicitudCompensacionReverso solicitud,
        PagoCreditoOriginalDatos pago,
        CancellationToken ct)
    {
        var tienePosterior = await _repositorio
            .ExisteOperacionPosteriorVigenteEnCredito(tx, pago.CreditoId, pago.PagoId, original.TransaccionId, ct)
            .ConfigureAwait(false);
        if (tienePosterior)
        {
            return Error.Funcional(
                "E-CRE-REVERSO-ORDEN",
                "Los pagos de crédito deben revertirse en orden inverso (LIFO); existe un pago, precancelación o alivio posterior vigente.");
        }

        var detalles = await _repositorio
            .ListarDetallesPagoCredito(tx, pago.PagoId, ct)
            .ConfigureAwait(false);
        if (detalles.Count == 0)
        {
            return Error.Funcional(
                "E-CRE-PAGO-SIN-DETALLE",
                "El pago de crédito no tiene imputaciones registradas para compensar.");
        }

        var conciliacion = ConciliacionCobro.Validar(pago.ValorPagoCentavos, detalles.Select(static d => d.ValorCentavos));
        if (conciliacion.EsFallo)
        {
            return conciliacion.Error;
        }

        long totalCapitalRevertido = 0;
        long totalInteresRevertido = 0;
        var cuotasRestauradas = 0;

        foreach (var grupoCuota in detalles.GroupBy(static d => d.CuotaId))
        {
            var cuota = await _repositorio
                .ObtenerCuotaCredito(tx, grupoCuota.Key, ct)
                .ConfigureAwait(false);
            if (cuota is null)
            {
                return Error.Funcional(
                    CodigosError.PersistenciaReferencia,
                    "No se encontró la cuota de crédito asociada a la imputación del pago.");
            }

            long capitalRevertir = 0;
            long interesRevertir = 0;
            foreach (var detalle in grupoCuota)
            {
                if (string.Equals(detalle.Componente, "CAPITAL", StringComparison.Ordinal))
                {
                    capitalRevertir = checked(capitalRevertir + detalle.ValorCentavos);
                }
                else if (string.Equals(detalle.Componente, "INTERES", StringComparison.Ordinal))
                {
                    interesRevertir = checked(interesRevertir + detalle.ValorCentavos);
                }
                else if (string.Equals(detalle.Componente, "MORA", StringComparison.Ordinal) && detalle.ValorCentavos > 0)
                {
                    if (detalle.CargoId is not { } cargoId || cargoId == Guid.Empty)
                    {
                        return Error.Funcional(
                            CodigosError.PersistenciaReferencia,
                            "El detalle de mora del pago a revertir no referencia un cargo de mora válido.");
                    }

                    var restaurado = await _repositorio
                        .RestaurarCargoCreditoMora(tx, cargoId, detalle.ValorCentavos, ct)
                        .ConfigureAwait(false);
                    if (!restaurado)
                    {
                        return Error.Funcional(
                            "E-CRE-CARGO-REVERSO",
                            "El monto pagado del cargo de mora no permite deshacer la imputación del pago.");
                    }
                }
            }

            var nuevoCapitalPagado = checked(cuota.CapitalPagadoCentavos - capitalRevertir);
            var nuevoInteresPagado = checked(cuota.InteresPagadoCentavos - interesRevertir);
            if (nuevoCapitalPagado < 0 || nuevoInteresPagado < 0)
            {
                return Error.Funcional(
                    "E-CRE-CUOTA-SALDO-INVALIDO",
                    "Los valores pagados de la cuota no permiten deshacer la imputación del pago.");
            }

            string estadoCuota;
            if (nuevoCapitalPagado == 0 && nuevoInteresPagado == 0)
            {
                estadoCuota = cuota.Vencimiento < solicitud.FechaOperativa ? "VENCIDA" : "PENDIENTE";
            }
            else if (nuevoCapitalPagado >= cuota.CapitalCentavos && nuevoInteresPagado >= cuota.InteresCentavos)
            {
                estadoCuota = "PAGADA";
            }
            else
            {
                estadoCuota = "PARCIAL";
            }

            await _repositorio
                .ActualizarCuotaCredito(tx, cuota.CuotaId, nuevoCapitalPagado, nuevoInteresPagado, estadoCuota, ct)
                .ConfigureAwait(false);

            totalCapitalRevertido = checked(totalCapitalRevertido + capitalRevertir);
            totalInteresRevertido = checked(totalInteresRevertido + interesRevertir);
            cuotasRestauradas++;
        }

        var nuevoSaldoCapital = checked(pago.SaldoCapitalCreditoCentavos + totalCapitalRevertido);
        var nuevoEstadoCredito = string.Equals(pago.EstadoCredito, "CANCELADO", StringComparison.Ordinal)
            ? "VIGENTE"
            : pago.EstadoCredito;

        await _repositorio
            .ActualizarCreditoTrasReversoPago(
                tx,
                pago.CreditoId,
                nuevoSaldoCapital,
                nuevoEstadoCredito,
                solicitud.FechaOperativa,
                totalInteresRevertido,
                ct)
            .ConfigureAwait(false);

        return new ResultadoCompensacionReverso(
            original.TransaccionId,
            solicitud.TransaccionReversoId,
            "PAGO_CREDITO",
            MovimientosAhorroCompensados: 0,
            MovimientosCompensacionIds: [],
            CuotasRestauradas: cuotasRestauradas,
            CreditoRestauradoId: pago.CreditoId,
            EstadoCreditoResultante: nuevoEstadoCredito,
            CargoRestauradoId: null,
            SaldoCargoResultanteCentavos: null);
    }

    private async Task<Resultado<ResultadoCompensacionReverso>> CompensarCobroCargoAsync(
        ITransaccionUnidadDeTrabajo tx,
        TransaccionParaReversoDatos original,
        SolicitudCompensacionReverso solicitud,
        CancellationToken ct)
    {
        var cargo = await _repositorio
            .ResolverCargoSocioParaReverso(
                tx,
                solicitud.CargoSocioId,
                original.AsientoId,
                original.SocioId,
                original.DocumentoSoporte,
                original.ValorCentavos,
                ct)
            .ConfigureAwait(false);

        if (cargo is null)
        {
            return Error.Funcional(
                "E-PER-CARGO-NO-ENCONTRADO",
                "No se encontró el cargo al socio asociado a la transacción a revertir.");
        }

        if (string.Equals(cargo.Estado, "CONDONADO", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-PER-CARGO-CONDONADO",
                "No se puede revertir el cobro de un cargo que se encuentra condonado.");
        }

        var nuevoPagado = checked(cargo.PagadoCentavos - original.ValorCentavos);
        if (nuevoPagado < 0)
        {
            return Error.Funcional(
                "E-PER-CARGO-SALDO-INVALIDO",
                "El monto pagado del cargo al socio es menor que el valor de la transacción a revertir.");
        }

        await _repositorio
            .RestaurarCargoSocio(tx, cargo.CargoSocioId, nuevoPagado, ct)
            .ConfigureAwait(false);

        var saldoPendiente = checked(cargo.ValorCentavos - nuevoPagado);
        return new ResultadoCompensacionReverso(
            original.TransaccionId,
            solicitud.TransaccionReversoId,
            "CARGO_SOCIO",
            MovimientosAhorroCompensados: 0,
            MovimientosCompensacionIds: [],
            CuotasRestauradas: 0,
            CreditoRestauradoId: null,
            EstadoCreditoResultante: null,
            CargoRestauradoId: cargo.CargoSocioId,
            SaldoCargoResultanteCentavos: saldoPendiente);
    }
}
