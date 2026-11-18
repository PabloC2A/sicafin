using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Contrato de préstamo de un socio.
/// Foto de tasa/monto/plazo al solicitar; la tabla francesa se genera al
/// aprobar. El cobro de cuotas aplica el pago a la mora, los cargos, el interés y el capital, en ese orden.
/// </summary>
public sealed class Credito : AgregadoRaiz
{
    public string NumeroCredito { get; private set; } = null!;
    public Guid ClienteId { get; private set; }
    public Guid ProductoCreditoId { get; private set; }
    public Guid SucursalId { get; private set; }
    public Guid? OficialId { get; private set; }
    public decimal MontoSolicitado { get; private set; }
    public decimal MontoAprobado { get; private set; }
    public decimal TasaAnual { get; private set; }
    public decimal TasaMoraAnual { get; private set; }
    /// <summary>Foto de la base anual de mora del producto (360 o 365).</summary>
    public int BaseMoraDias { get; private set; } = 365;
    public int PlazoMeses { get; private set; }
    public bool RequiereGarante { get; private set; }
    public EstadoCredito Estado { get; private set; }
    public DateOnly FechaSolicitud { get; private set; }
    public DateOnly? FechaAprobacion { get; private set; }
    public string? AprobadoPor { get; private set; }
    public DateOnly? FechaDesembolso { get; private set; }
    public string? MotivoRechazo { get; private set; }
    public string? RechazadoPor { get; private set; }
    private readonly List<CuotaCredito> _cuotas = [];
    private readonly List<GaranteCredito> _garantes = [];
    private readonly List<GarantiaCredito> _garantias = [];
    private readonly List<TransaccionCredito> _transacciones = [];
    private readonly List<CargoCredito> _cargos = [];
    private readonly List<CuotaRetirada> _cuotasRetiradas = [];

    public IReadOnlyList<CuotaCredito> Cuotas => _cuotas.AsReadOnly();
    public IReadOnlyList<GaranteCredito> Garantes => _garantes.AsReadOnly();
    public IReadOnlyList<GarantiaCredito> Garantias => _garantias.AsReadOnly();
    public IReadOnlyList<TransaccionCredito> Transacciones => _transacciones.AsReadOnly();
    public IReadOnlyList<CargoCredito> Cargos => _cargos.AsReadOnly();
    /// <summary>Foto de cuotas retiradas por reestructuras (trazabilidad).</summary>
    public IReadOnlyList<CuotaRetirada> CuotasRetiradas => _cuotasRetiradas.AsReadOnly();
    /// <summary>Excedente pagado sobre lo adeudado: queda a favor del socio (pasivo).</summary>
    public decimal SaldoAFavor { get; private set; }
    /// <summary>Número de reestructuras aplicadas (trazabilidad SEPS).</summary>
    public int Reestructuras { get; private set; }
    /// <summary>Cobertura mínima exigible de garantías prendarias (% sobre el monto).</summary>
    public decimal CoberturaMinimaPorcentaje { get; private set; }

    private Credito() { }

    private void RegistrarTransaccion(TransaccionCredito movimiento)
    {
        movimiento.EstablecerSecuencia(_transacciones.Count == 0 ? 1 : _transacciones.Max(t => t.Secuencia) + 1);
        _transacciones.Add(movimiento);
    }

    /// <summary>
    /// Rechaza tablas degeneradas (cuotas en cero por redondeo con montos
    /// ínfimos): esas cuotas nunca se saldarían y bloquearían el cierre.
    /// </summary>
    private static void ValidarTablaSinCuotasEnCero(
        IReadOnlyList<CalculadoraCredito.LineaConVencimiento> lineas)
    {
        if (lineas.Any(l => l.Capital + l.Interes == 0))
            throw new DomainException(
                "El monto es insuficiente para el plazo: la tabla generaría cuotas en cero. Aumente el monto o reduzca el plazo.");
    }

    public static Credito Solicitar(
        string numeroCredito,
        Guid clienteId,
        Guid productoCreditoId,
        Guid sucursalId,
        Guid? oficialId,
        decimal tasaAnual,
        decimal tasaMoraAnual,
        decimal montoMinimo,
        decimal montoMaximo,
        int plazoMaximoMeses,
        bool requiereGarante,
        decimal monto,
        int plazoMeses,
        DateOnly fechaSolicitud,
        int baseMoraDias = 365,
        decimal coberturaMinimaPorcentaje = 0)
    {
        if (string.IsNullOrWhiteSpace(numeroCredito) || !Common.GeneradorNumeroCuenta.EsValido(numeroCredito.Trim(), "CRE"))
            throw new DomainException("El número de crédito no tiene un formato válido (CRE-01-000001).");
        if (clienteId == Guid.Empty)
            throw new DomainException("El cliente es obligatorio.");
        if (productoCreditoId == Guid.Empty)
            throw new DomainException("El producto es obligatorio.");
        if (sucursalId == Guid.Empty)
            throw new DomainException("La sucursal es obligatoria.");
        if (monto < montoMinimo || monto > montoMaximo)
            throw new DomainException($"El monto debe estar entre {montoMinimo:N2} y {montoMaximo:N2}.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto admite máximo 2 decimales (USD).");
        if (Math.Round(tasaAnual, 2) != tasaAnual || Math.Round(tasaMoraAnual, 2) != tasaMoraAnual)
            throw new DomainException("Las tasas admiten máximo 2 decimales.");
        if (baseMoraDias is not (360 or 365))
            throw new DomainException("La base anual de mora es 360 o 365 días.");
        if (plazoMeses <= 0 || plazoMeses > plazoMaximoMeses)
            throw new DomainException($"El plazo debe estar entre 1 y {plazoMaximoMeses} meses.");
        if (monto < plazoMeses * 0.01m)
            throw new DomainException("El monto debe ser suficiente para cubrir al menos un centavo por cuota.");

        var credito = new Credito
        {
            NumeroCredito = numeroCredito.Trim(),
            ClienteId = clienteId,
            ProductoCreditoId = productoCreditoId,
            SucursalId = sucursalId,
            OficialId = oficialId == Guid.Empty ? null : oficialId,
            MontoSolicitado = monto,
            MontoAprobado = 0,
            TasaAnual = tasaAnual,
            TasaMoraAnual = tasaMoraAnual,
            BaseMoraDias = baseMoraDias,
            PlazoMeses = plazoMeses,
            RequiereGarante = requiereGarante,
            CoberturaMinimaPorcentaje = coberturaMinimaPorcentaje,
            Estado = EstadoCredito.Solicitado,
            FechaSolicitud = fechaSolicitud,
            SaldoAFavor = 0
        };

        credito.AgregarEvento(new Eventos.CreditoSolicitado(credito.Id, credito.NumeroCredito, credito.ClienteId, monto));
        return credito;
    }

    /// <summary>Máximo de garantes activos simultáneos por crédito.</summary>
    public const int MaximoGarantesActivos = 3;

    public void AgregarGarante(Guid clienteId, string nombres, string cedula, decimal montoGarantia, TipoGarante tipo = TipoGarante.Socio)
    {
        if (Estado != EstadoCredito.Solicitado)
            throw new DomainException("Solo se agregan garantes a créditos solicitados.");
        if (_garantes.Count(g => g.Estado == EstadoGarante.Activo) >= MaximoGarantesActivos)
            throw new DomainException($"El crédito admite máximo {MaximoGarantesActivos} garantes activos.");

        if (tipo == TipoGarante.Socio)
        {
            if (clienteId == Guid.Empty)
                throw new DomainException("El cliente garante es obligatorio.");
            if (clienteId == ClienteId)
                throw new DomainException("El solicitante no puede ser su propio garante.");
            if (Garantes.Any(g => g.Tipo == TipoGarante.Socio && g.ClienteId == clienteId))
                throw new DomainException("Ese socio ya es garante de este crédito.");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(cedula))
                throw new DomainException("La cédula del garante externo es obligatoria.");
            if (Garantes.Any(g => g.Tipo == TipoGarante.Externo && g.Cedula == cedula.Trim()))
                throw new DomainException("Ese garante externo ya avala este crédito.");
        }

        _garantes.Add(new GaranteCredito(clienteId, nombres, cedula, montoGarantia, tipo));
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>Retira un garante en solicitud (equiv. WITHDRAWN: se conserva el rastro).</summary>
    public void RetirarGarante(int indice)
    {
        if (Estado != EstadoCredito.Solicitado)
            throw new DomainException("Solo se retiran garantes de créditos solicitados.");
        if (indice < 0 || indice >= _garantes.Count)
            throw new DomainException("El garante no existe.");

        _garantes[indice].Retirar();
        ModificadoEn = DateTime.UtcNow;
    }

    public void AgregarGarantia(string descripcion, decimal valorDeclarado)
    {
        if (Estado != EstadoCredito.Solicitado)
            throw new DomainException("Solo se agregan garantías a créditos solicitados.");

        _garantias.Add(new GarantiaCredito(descripcion, valorDeclarado));
        ModificadoEn = DateTime.UtcNow;
    }

    public void RegistrarAvaluoGarantia(int indice, decimal avaluo, DateOnly fecha)
    {
        if (Estado != EstadoCredito.Solicitado)
            throw new DomainException("Solo se registran avalúos a créditos solicitados.");
        if (indice < 0 || indice >= _garantias.Count)
            throw new DomainException("Índice de garantía no válido.");

        _garantias[indice].RegistrarAvaluo(avaluo, fecha, MontoSolicitado);
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Aprueba y genera la tabla francesa con primera cuota a 30 días.
    /// </summary>
    public void Aprobar(string aprobadoPor, DateOnly fechaAprobacion)
        => AprobarConDiaHabil(aprobadoPor, fechaAprobacion, null, true, null);

    /// <summary>
    /// Aprueba trasladando vencimientos que caigan en día inhábil (feriado o
    /// fin de semana según calendario de la caja) al siguiente día hábil.
    /// </summary>
    public void AprobarConDiaHabil(
        string aprobadoPor,
        DateOnly fechaAprobacion,
        Func<DateOnly, bool>? esInhabil,
        bool trasladar = true,
        Func<DateOnly, DateOnly?>? trasladoEspecifico = null)
    {
        if (Estado != EstadoCredito.Solicitado)
            throw new DomainException("Solo se aprueban créditos solicitados.");
        if (string.IsNullOrWhiteSpace(aprobadoPor))
            throw new DomainException("El usuario que aprueba es obligatorio.");
        if (RequiereGarante && !Garantes.Any(g => g.Estado == EstadoGarante.Activo))
            throw new DomainException("El producto exige al menos un garante activo.");
        if (CoberturaMinimaPorcentaje > 0)
        {
            var valorGarantias = Garantias.Sum(g => g.Avaluo > 0 ? g.Avaluo : g.ValorDeclarado);
            var cobertura = MontoSolicitado > 0 ? Redondeo.ADosDecimales(valorGarantias / MontoSolicitado * 100m) : 0m;
            if (cobertura < CoberturaMinimaPorcentaje)
                throw new DomainException($"La cobertura de garantías ({cobertura:N2}%) es inferior a la requerida ({CoberturaMinimaPorcentaje:N2}%).");
        }

        // La tabla se genera y valida ANTES de mutar estado: si es degenerada
        // el crédito debe quedar intacto en Solicitado.
        var lineas = CalculadoraCredito.TablaFrancesaConVencimientos(
            MontoSolicitado, TasaAnual, PlazoMeses, fechaAprobacion, esInhabil, trasladar, trasladoEspecifico);
        ValidarTablaSinCuotasEnCero(lineas);

        MontoAprobado = MontoSolicitado;
        FechaAprobacion = fechaAprobacion;
        AprobadoPor = aprobadoPor.Trim();
        Estado = EstadoCredito.Aprobado;

        foreach (var linea in lineas)
            _cuotas.Add(new CuotaCredito(linea.Numero, linea.Vencimiento, linea.Capital, linea.Interes));

        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CreditoAprobado(Id, NumeroCredito, MontoAprobado));
    }

    public void Rechazar(string motivo, string usuarioId)
    {
        if (Estado != EstadoCredito.Solicitado)
            throw new DomainException("Solo se rechazan créditos solicitados.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("El motivo del rechazo es obligatorio.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");

        Estado = EstadoCredito.Rechazado;
        MotivoRechazo = motivo.Trim();
        RechazadoPor = usuarioId.Trim();
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Desembolsa y regenera la tabla con base en la fecha real de desembolso
    /// Si el desembolso es posterior a la
    /// aprobación, los vencimientos corren; si es el mismo día, la tabla es idéntica.
    /// </summary>
    public void Desembolsar(
        string usuarioId,
        DateOnly fechaDesembolso,
        Guid? medioPagoId = null,
        Guid? turnoId = null,
        Func<DateOnly, bool>? esInhabil = null,
        bool trasladar = true)
    {
        if (Estado != EstadoCredito.Aprobado)
            throw new DomainException("Solo se desembolsan créditos aprobados.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario que desembolsa es obligatorio.");
        if (FechaAprobacion.HasValue && fechaDesembolso < FechaAprobacion.Value)
            throw new DomainException("El desembolso no puede ser anterior a la aprobación.");

        // Regenera la tabla sobre lo aprobado con la fecha real (aún sin abonos,
        // así que es seguro reemplazarla).
        var lineas = CalculadoraCredito.TablaFrancesaConVencimientos(
            MontoAprobado, TasaAnual, PlazoMeses, fechaDesembolso, esInhabil, trasladar);
        ValidarTablaSinCuotasEnCero(lineas);
        _cuotas.Clear();
        foreach (var linea in lineas)
            _cuotas.Add(new CuotaCredito(linea.Numero, linea.Vencimiento, linea.Capital, linea.Interes));

        Estado = EstadoCredito.Activo;
        FechaDesembolso = fechaDesembolso;
        RegistrarTransaccion(new TransaccionCredito(
            TipoTransaccionCredito.Desembolso, MontoAprobado, fechaDesembolso, usuarioId.Trim(), turnoId, medioPagoId));
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CreditoDesembolsado(Id, NumeroCredito, MontoAprobado));
    }

    /// <summary>
    /// Mora generada por una cuota a la fecha de pago: días vencidos × tasa
    /// de mora sobre el CAPITAL insoluto de la cuota (el interés no genera
    /// mora, sin anatocismo) con la base anual del producto, más la mora
    /// pendiente de períodos anteriores. Respeta abonos previos.
    /// </summary>
    public decimal MoraCuota(CuotaCredito cuota, DateOnly fechaPago)
    {
        if (fechaPago <= cuota.Vencimiento)
            return 0;

        var insolutoCapital = cuota.Capital - cuota.CapitalPagado;
        if (insolutoCapital <= 0)
            return cuota.MoraPendienteAnterior;

        var fechaInicio = cuota.FechaUltimoAbono.HasValue && cuota.FechaUltimoAbono.Value > cuota.Vencimiento
            ? cuota.FechaUltimoAbono.Value
            : cuota.Vencimiento;

        var dias = Math.Max(0, fechaPago.DayNumber - fechaInicio.DayNumber);
        var moraPeriodo = Redondeo.ADosDecimales(insolutoCapital * TasaMoraAnual / 100m / BaseMoraDias * dias);

        return cuota.MoraPendienteAnterior + moraPeriodo;
    }

    public decimal TotalAdeudado(DateOnly fecha) =>
        Cuotas.Where(c => c.Estado == EstadoCuota.Pendiente)
              .Sum(c => c.SaldoCuota + MoraCuota(c, fecha))
        + Cargos.Where(c => c.Estado == EstadoCargoCredito.Pendiente).Sum(c => c.Saldo);

    /// <summary>
    /// Liquidación total para precancelar a la fecha (estilo foreclosure):
    /// capital insoluto + interés VENCIDO no pagado (el interés futuro no se
    /// cobra) + mora exigible + cargos pendientes.
    /// </summary>
    public decimal TotalPrecancelacion(DateOnly fecha) =>
        SaldoCapital
        + Cuotas.Where(c => c.Estado == EstadoCuota.Pendiente && fecha > c.Vencimiento)
                .Sum(c => c.Interes - c.InteresPagado)
        + Cuotas.Where(c => c.Estado == EstadoCuota.Pendiente).Sum(c => MoraCuota(c, fecha))
        + Cargos.Where(c => c.Estado == EstadoCargoCredito.Pendiente).Sum(c => c.Saldo);

    /// <summary>
    /// Pliego de cargos del crédito (apertura, desgravamen, cobranza): el costo
    /// no contamina capital/interés y se cobra con asiento separado.
    /// </summary>
    public void AplicarCargo(
        Guid cargoId,
        string nombre,
        TipoCargoCredito tipo,
        MomentoCargoCredito momento,
        decimal monto,
        int? cuotaNumero = null)
    {
        if (Estado != EstadoCredito.Solicitado && Estado != EstadoCredito.Aprobado && Estado != EstadoCredito.Activo)
            throw new DomainException("Solo se aplican cargos a créditos vigentes.");
        if (momento == MomentoCargoCredito.Cuota && cuotaNumero.HasValue)
        {
            var cuota = Cuotas.FirstOrDefault(c => c.Numero == cuotaNumero.Value)
                ?? throw new DomainException($"La cuota {cuotaNumero.Value} no existe en la tabla.");
            if (cuota.Estado != EstadoCuota.Pendiente)
                throw new DomainException($"La cuota {cuotaNumero.Value} ya está pagada.");
        }

        _cargos.Add(new CargoCredito(cargoId, nombre, tipo, momento, monto, cuotaNumero));
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Condona un cargo pendiente (equiv. WAIVE_CHARGES): cambia estado y deja
    /// transacción Exoneracion con el valor condonado (sin efectivo). No reversible.
    /// </summary>
    public void ExonerarCargo(int indice, string motivo, string usuarioId, DateOnly fecha)
    {
        if (indice < 0 || indice >= Cargos.Count)
            throw new DomainException("El cargo no existe.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("La exoneración exige motivo.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");

        var cargo = Cargos[indice];
        if (cargo.Saldo <= 0)
            throw new DomainException("El cargo no tiene saldo por exonerar.");
        cargo.Exonerar();

        var exoneracion = new TransaccionCredito(
            TipoTransaccionCredito.Exoneracion, cargo.Saldo, fecha, usuarioId.Trim());
        exoneracion.DefinirDesglose(0, 0, 0, cargo.Saldo);
        RegistrarTransaccion(exoneracion);

        ModificadoEn = DateTime.UtcNow;
        CerrarSiSaldado(fecha);
    }

    public void AnularCargo(int indice, string motivo, DateOnly fecha)
    {
        if (indice < 0 || indice >= Cargos.Count)
            throw new DomainException("El cargo no existe.");
        Cargos[indice].Anular(motivo);
        ModificadoEn = DateTime.UtcNow;
        CerrarSiSaldado(fecha);
    }

    /// <summary>
    /// Aplica un pago a las cuotas más antiguas: mora, cargos, interés,
    /// capital (orden de imputación de la caja). Compatibilidad: estricto,
    /// rechaza el excedente. Devuelve (aCapital, aInteres, aMora).
    /// </summary>
    public (decimal ACapital, decimal AInteres, decimal AMora) AplicarPago(
        decimal monto,
        DateOnly fechaPago,
        Guid medioPagoId,
        string usuarioId,
        Guid? turnoId = null,
        string? referencia = null,
        string? banco = null)
    {
        var r = AplicarPagoConCargos(monto, fechaPago, medioPagoId, usuarioId, false, turnoId, referencia, banco);
        return (r.ACapital, r.AInteres, r.AMora);
    }

    /// <summary>
    /// Imputación completa: mora → cargos → interés → capital vencido/corriente.
    /// Con permiteExcedente=true el sobrante queda como SaldoAFavor del socio
    /// (pasivo) y se registra Transaccion Sobrepago; si no, exceder lanza.
    /// Devuelve el desglose para contabilizar (capital, interés, mora y cargos).
    /// </summary>
    public (decimal ACapital, decimal AInteres, decimal AMora, decimal ACargo, decimal Sobrepago) AplicarPagoConCargos(
        decimal monto,
        DateOnly fechaPago,
        Guid medioPagoId,
        string usuarioId,
        bool permiteExcedente = false,
        Guid? turnoId = null,
        string? referencia = null,
        string? banco = null)
    {
        if (Estado != EstadoCredito.Activo)
            throw new DomainException("Solo se pagan cuotas de créditos activos.");
        if (monto <= 0)
            throw new DomainException("El pago debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El pago admite máximo 2 decimales (USD).");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");

        var adeudado = TotalAdeudado(fechaPago);
        if (monto > adeudado && !permiteExcedente)
            throw new DomainException(
                $"El pago ({monto:N2}) excede lo adeudado ({adeudado:N2}).");

        var (aCapital, aInteres, aMora, aCargo, resto) = Imputar(monto, fechaPago);

        decimal sobrepago = 0;
        if (resto > 0)
        {
            sobrepago = resto;
            SaldoAFavor += sobrepago;
            resto = 0;
        }

        // Si todo es excedente no hay pago que registrar: solo el Sobrepago
        // (un Pago en cero rompería la inmutabilidad del libro).
        var aplicado = monto - sobrepago;
        if (aplicado > 0)
        {
            var pago = new TransaccionCredito(
                TipoTransaccionCredito.Pago, aplicado,
                fechaPago, usuarioId.Trim(), turnoId, medioPagoId, referencia, banco);
            pago.DefinirDesglose(aCapital, aInteres, aMora, aCargo);
            RegistrarTransaccion(pago);
        }

        if (sobrepago > 0)
            RegistrarTransaccion(new TransaccionCredito(
                TipoTransaccionCredito.Sobrepago, sobrepago, fechaPago, usuarioId.Trim(), turnoId, medioPagoId, referencia, banco));

        ModificadoEn = DateTime.UtcNow;

        CerrarSiSaldado(fechaPago);

        return (aCapital, aInteres, aMora, aCargo, sobrepago);
    }

    /// <summary>
    /// Devuelve saldo a favor al socio en efectivo (equiv. CREDIT_BALANCE_REFUND):
    /// descuenta el favor y deja rastro. El handler mueve el efectivo por turno
    /// y contabiliza. No reversible (como la ejecución de garante).
    /// </summary>
    public TransaccionCredito ReembolsarFavor(
        decimal monto,
        DateOnly fecha,
        string usuarioId,
        Guid? turnoId = null,
        Guid? medioPagoId = null)
    {
        if (Estado != EstadoCredito.Activo && Estado != EstadoCredito.Pagado)
            throw new DomainException("Solo se devuelve saldo a favor de créditos activos o pagados.");
        if (monto <= 0)
            throw new DomainException("El monto debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto admite máximo 2 decimales (USD).");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");
        if (monto > SaldoAFavor)
            throw new DomainException(
                $"El reembolso ({monto:N2}) excede el saldo a favor ({SaldoAFavor:N2}).");

        SaldoAFavor -= monto;
        var reembolso = new TransaccionCredito(
            TipoTransaccionCredito.ReembolsoFavor, monto, fecha, usuarioId.Trim(), turnoId, medioPagoId);
        RegistrarTransaccion(reembolso);
        ModificadoEn = DateTime.UtcNow;
        return reembolso;
    }

    /// <summary>
    /// Núcleo de imputación compartido por pagos y ejecuciones de garante:
    /// mora → cargos de la cuota → interés → capital por cuota antigua, luego
    /// cargos globales. Devuelve el desglose y lo no imputado.
    /// </summary>
    private (decimal ACapital, decimal AInteres, decimal AMora, decimal ACargo, decimal Resto) Imputar(
        decimal monto, DateOnly fecha)
    {
        decimal aCapital = 0, aInteres = 0, aMora = 0, aCargo = 0;
        var resto = monto;

        foreach (var cuota in _cuotas.Where(c => c.Estado == EstadoCuota.Pendiente).OrderBy(c => c.Numero))
        {
            if (resto <= 0) break;

            var moraExigible = MoraCuota(cuota, fecha);
            var mora = Math.Min(moraExigible, resto);
            resto -= mora;
            aMora += mora;

            // Cargos pegados a esta cuota (pendientes).
            foreach (var cargo in _cargos
                .Where(c => c.Estado == EstadoCargoCredito.Pendiente
                    && c.Momento == MomentoCargoCredito.Cuota
                    && c.CuotaNumero == cuota.Numero)
                .ToList())
            {
                if (resto <= 0) break;
                var abono = Math.Min(cargo.Saldo, resto);
                cargo.AplicarAbono(abono);
                resto -= abono;
                aCargo += abono;
            }

            var interes = Math.Min(cuota.Interes - cuota.InteresPagado, resto);
            resto -= interes;
            aInteres += interes;

            var capital = Math.Min(cuota.Capital - cuota.CapitalPagado, resto);
            resto -= capital;
            aCapital += capital;

            if (capital > 0 || interes > 0 || mora > 0)
                cuota.AplicarAbono(capital, interes, mora, fecha, moraExigible);
        }

        // Cargos globales (desembolso/vencimiento) o cargos pendientes remanentes al final de la imputación.
        foreach (var cargo in _cargos
            .Where(c => c.Estado == EstadoCargoCredito.Pendiente)
            .ToList())
        {
            if (resto <= 0) break;
            var abono = Math.Min(cargo.Saldo, resto);
            cargo.AplicarAbono(abono);
            resto -= abono;
            aCargo += abono;
        }

        return (aCapital, aInteres, aMora, aCargo, resto);
    }

    /// <summary>Cierra a Pagado solo con cuotas pagadas, sin cargos
    /// pendientes y sin mora exigible a la fecha; libera garantes activos.</summary>
    private void CerrarSiSaldado(DateOnly fecha)
    {
        if (Estado == EstadoCredito.Activo
            && _cuotas.All(c => c.Estado == EstadoCuota.Pagada)
            && _cargos.All(c => c.Estado != EstadoCargoCredito.Pendiente)
            && _cuotas.All(c => MoraCuota(c, fecha) <= 0))
        {
            Estado = EstadoCredito.Pagado;
            foreach (var g in _garantes.Where(g => g.Estado == EstadoGarante.Activo))
                g.Liberar();
            AgregarEvento(new Eventos.CreditoPagado(Id, NumeroCredito));
        }
    }

    /// <summary>
    /// Provisión de cartera ya registrada en la contabilidad (cuenta acumulada). La provisión diaria la lleva al monto de
    /// la base del día: el ajuste es la diferencia, así que correrla dos veces el mismo día no duplica nada.
    /// </summary>
    public decimal ProvisionAcumulada { get; private set; }

    /// <summary>
    /// Lleva la provisión acumulada a <paramref name="provisionObjetivo"/> y devuelve el ajuste que hay que contabilizar
    /// (negativo si la provisión baja).
    /// </summary>
    public decimal AjustarProvisionA(decimal provisionObjetivo)
    {
        if (provisionObjetivo < 0)
            throw new DomainException("La provisión no puede ser negativa.");

        var ajuste = provisionObjetivo - ProvisionAcumulada;
        if (ajuste == 0) return 0;
        ProvisionAcumulada = provisionObjetivo;
        ModificadoEn = DateTime.UtcNow;
        return ajuste;
    }

    public decimal SaldoCapital =>
        Cuotas.Sum(c => c.Capital - c.CapitalPagado);

    /// <summary>
    /// Interés devengado en el mes (para productos con devengo): suma del
    /// interés insoluto de las cuotas vencidas ese mes.
    /// </summary>
    public decimal CalcularDevengoMes(int anio, int mes) =>
        Cuotas.Where(c => c.Vencimiento.Year == anio && c.Vencimiento.Month == mes)
              .Sum(c => c.Interes - c.InteresPagado);

    /// <summary>Días de atraso del crédito: el mayor vencido impago a la fecha.</summary>
    public int DiasMora(DateOnly fecha) =>
        Cuotas.Where(c => c.Estado == EstadoCuota.Pendiente && fecha > c.Vencimiento)
              .Select(c => fecha.DayNumber - c.Vencimiento.DayNumber)
              .DefaultIfEmpty(0)
              .Max();

    /// <summary>
    /// Último movimiento reversible (Pago o Sobrepago no revertido): ignora
    /// reversiones y movimientos ya neutralizados. La capa de aplicación lo
    /// usa para decidir mapeo contable y medio antes de reversar.
    /// </summary>
    internal TransaccionCredito? UltimoMovimientoReversible()
    {
        var secuenciasReversadas = Transacciones
            .Where(t => t.Tipo == TipoTransaccionCredito.Reversion && t.SecuenciaReversada.HasValue)
            .Select(t => t.SecuenciaReversada!.Value)
            .ToHashSet();

        var ultimo = Transacciones
            .Where(t => t.Tipo != TipoTransaccionCredito.Reversion && !secuenciasReversadas.Contains(t.Secuencia))
            .LastOrDefault();

        return ultimo is { Tipo: TipoTransaccionCredito.Pago or TipoTransaccionCredito.Sobrepago }
            ? ultimo
            : null;
    }

    /// <summary>
    /// Anula el último pago: reabre las
    /// cuotas en orden inverso y registra la reversión enlazada al pago
    /// (mismo monto + cargos). Si el último es Sobrepago, se devuelve el valor
    /// a favor. Solo el último movimiento es reversible; el desembolso nunca.
    /// </summary>
    public TransaccionCredito ReversarUltimoPago(string motivo, string usuarioId, DateOnly fecha, Guid? turnoId = null)
    {
        if (Estado != EstadoCredito.Activo && Estado != EstadoCredito.Pagado)
            throw new DomainException("Solo se revierten pagos de créditos activos.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("La reversión exige motivo.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");
        if (Transacciones.Count == 0)
            throw new DomainException("Solo se puede reversar el último movimiento si es un pago.");

        var ultimo = UltimoMovimientoReversible()
            ?? throw new DomainException("Solo se puede reversar el último movimiento si es un pago.");

        // El sobrepago (valor a favor) se devuelve primero si es el último activo.
        if (ultimo.Tipo == TipoTransaccionCredito.Sobrepago)
        {
            var sobre = ultimo;
            if (sobre.Monto > SaldoAFavor)
                throw new DomainException("El valor a favor no cuadra con lo registrado.");
            SaldoAFavor -= sobre.Monto;
            var revSobre = new TransaccionCredito(
                TipoTransaccionCredito.Reversion, sobre.Monto, fecha, usuarioId.Trim(), turnoId ?? sobre.TurnoId,
                sobre.MedioPagoId, sobre.Referencia, sobre.Banco);
            revSobre.EstablecerReversoDe(sobre.Secuencia);
            RegistrarTransaccion(revSobre);
            ModificadoEn = DateTime.UtcNow;
            AgregarEvento(new Eventos.PagoCreditoRevertido(Id, NumeroCredito, sobre.Monto, motivo.Trim()));
            return revSobre;
        }

        var pago = ultimo;
        var rCap = pago.ACapital;
        var rInt = pago.AInteres;
        var rMor = pago.AMora;
        var rCar = pago.ACargo;
        var secuenciasReversadas = Transacciones
            .Where(t => t.Tipo == TipoTransaccionCredito.Reversion && t.SecuenciaReversada.HasValue)
            .Select(t => t.SecuenciaReversada!.Value)
            .ToHashSet();
        var ultimaReestructuraSeq = Transacciones
            .Where(t => t.Tipo == TipoTransaccionCredito.Reestructura)
            .Select(t => t.Secuencia)
            .DefaultIfEmpty(0)
            .Max();

        foreach (var cuota in Cuotas.Where(c => c.CapitalPagado + c.InteresPagado + c.MoraPagada > 0)
                                    .OrderByDescending(c => c.Numero))
        {
            if (rCap + rInt + rMor <= 0) break;

            var dCap = Math.Min(cuota.CapitalPagado, rCap);
            var dInt = Math.Min(cuota.InteresPagado, rInt);
            var dMor = Math.Min(cuota.MoraPagada, rMor);
            cuota.RevertirAbono(dCap, dInt, dMor);
            if ((cuota.CapitalPagado > 0 || cuota.InteresPagado > 0 || cuota.MoraPagada > 0)
                && pago.Fecha > cuota.Vencimiento)
            {
                // Si el único abono previo fue al día (o no hubo abonos en mora), limpia la fecha/mora;
                // si hubo otro abono vencido previo, descuenta la mora causada entre ambos para evitar doble conteo.
                var fechaAnterior = Transacciones
                    .Where(t => (t.Tipo == TipoTransaccionCredito.Pago || t.Tipo == TipoTransaccionCredito.EjecucionGarante)
                        && t.Secuencia > ultimaReestructuraSeq
                        && t.Secuencia < pago.Secuencia
                        && !secuenciasReversadas.Contains(t.Secuencia)
                        && t.Fecha > cuota.Vencimiento)
                    .Select(t => (DateOnly?)t.Fecha)
                    .Max();
                if (fechaAnterior is null)
                {
                    cuota.RestaurarEstadoMora(null, 0m);
                }
                else
                {
                    var diasTramo = Math.Max(0, pago.Fecha.DayNumber - fechaAnterior.Value.DayNumber);
                    var insolutoCapital = cuota.Capital - cuota.CapitalPagado;
                    var moraTramo = Redondeo.ADosDecimales(insolutoCapital * TasaMoraAnual / 100m / BaseMoraDias * diasTramo);
                    cuota.RestaurarEstadoMora(fechaAnterior.Value, cuota.MoraPendienteAnterior - moraTramo);
                }
            }
            rCap -= dCap;
            rInt -= dInt;
            rMor -= dMor;
        }

        // Cargos en orden inverso al pago (LIFO): se deshace lo último cobrado.
        var pagados = Cargos.Where(c => c.MontoPagado > 0)
            .OrderBy(c => c.Momento == MomentoCargoCredito.Cuota && c.CuotaNumero.HasValue
                && Cuotas.Any(q => q.Numero == c.CuotaNumero.Value) ? 0 : 1)
            .ThenBy(c => c.CuotaNumero ?? int.MaxValue)
            .ToList();
        for (var k = pagados.Count - 1; k >= 0; k--)
        {
            var cargo = pagados[k];
            if (rCar <= 0) break;
            var d = Math.Min(cargo.MontoPagado, rCar);
            cargo.RevertirAbono(d);
            rCar -= d;
        }

        if (rCap + rInt + rMor + rCar != 0)
            throw new DomainException("La reversión no cuadra con los abonos registrados.");

        var reversion = new TransaccionCredito(
            TipoTransaccionCredito.Reversion, pago.Monto, fecha, usuarioId.Trim(), turnoId ?? pago.TurnoId,
            pago.MedioPagoId, pago.Referencia, pago.Banco);
        reversion.DefinirDesglose(pago.ACapital, pago.AInteres, pago.AMora, pago.ACargo);
        reversion.EstablecerReversoDe(pago.Secuencia);
        RegistrarTransaccion(reversion);

        if (Estado == EstadoCredito.Pagado)
        {
            Estado = EstadoCredito.Activo;
            foreach (var g in _garantes.Where(g => g.Estado == EstadoGarante.Liberado))
                g.ReactivarPorReversion();
        }

        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.PagoCreditoRevertido(Id, NumeroCredito, pago.Monto, motivo.Trim()));
        return reversion;
    }

    /// <summary>
    /// Ejecuta al garante solidario: descuenta de su aval e imputa el cobro
    /// a la deuda (mora → cargos → interés → capital); el remanente queda a
    /// favor del socio. El handler mueve el efectivo y contabiliza con el desglose devuelto.
    /// Patrón State: solo en créditos activos.
    /// </summary>
    public EjecucionDeGarante EjecutarGarante(int indice, decimal monto, string usuarioId, DateOnly fecha)
    {
        if (Estado != EstadoCredito.Activo)
            throw new DomainException("Solo se ejecuta garante en créditos activos.");
        if (indice < 0 || indice >= _garantes.Count)
            throw new DomainException("El garante no existe.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");
        if (monto <= 0)
            throw new DomainException("El monto a ejecutar debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto admite máximo 2 decimales (USD).");

        var totalAdeudado = TotalAdeudado(fecha);
        if (monto > totalAdeudado)
            throw new DomainException($"El monto a ejecutar ({monto:N2}) no puede exceder el total adeudado ({totalAdeudado:N2}).");

        var garante = _garantes[indice];
        garante.Ejecutar(monto);

        var (aCapital, aInteres, aMora, aCargo, resto) = Imputar(monto, fecha);
        decimal sobrepago = 0;
        if (resto > 0)
        {
            sobrepago = resto;
            SaldoAFavor += sobrepago;
        }

        var cobro = new TransaccionCredito(
            TipoTransaccionCredito.EjecucionGarante, monto, fecha, usuarioId.Trim());
        cobro.DefinirDesglose(aCapital, aInteres, aMora, aCargo);
        RegistrarTransaccion(cobro);
        if (sobrepago > 0)
            RegistrarTransaccion(new TransaccionCredito(
                TipoTransaccionCredito.Sobrepago, sobrepago, fecha, usuarioId.Trim()));

        ModificadoEn = DateTime.UtcNow;
        CerrarSiSaldado(fecha);
        return new EjecucionDeGarante(indice, monto, aCapital, aInteres, aMora, aCargo, sobrepago);
    }

    public void CambiarOficial(Guid? nuevoOficialId, string usuarioId)
    {
        if (Estado != EstadoCredito.Activo && Estado != EstadoCredito.Aprobado)
            throw new DomainException("Solo se reasigna cartera vigente.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");

        OficialId = nuevoOficialId == Guid.Empty ? null : nuevoOficialId;
        ModificadoEn = DateTime.UtcNow;
        ModificadoPor = usuarioId.Trim();
    }

    /// <summary>
    /// Reestructura: regenera las cuotas pendientes (o solo las vencidas desde
    /// <see cref="SolicitudReestructura.Desde"/>) sobre el saldo de capital,
    /// con nuevo plazo/tasa y gracia. Las pagadas y las anteriores al desde
    /// quedan intactas (foto). Interés vencido y mora exigible de las cuotas
    /// retiradas se preservan como cargos explícitos.
    /// Estrategia: tabla francesa sobre saldo + vencimientos día hábil.
    /// </summary>
    public void AplicarReestructura(
        SolicitudReestructura solicitud,
        DateOnly fechaAplicacion,
        Func<DateOnly, bool>? esInhabil = null)
    {
        if (Estado != EstadoCredito.Activo)
            throw new DomainException("Solo se reestructuran créditos activos.");
        if (solicitud.Estado != EstadoSolicitudReestructura.Aprobada)
            throw new DomainException("La solicitud debe estar aprobada.");
        if (solicitud.CreditoId != Id)
            throw new DomainException("La solicitud es de otro crédito.");

        var aRetirar = Cuotas
            .Where(c => c.Estado == EstadoCuota.Pendiente
                && (!solicitud.Desde.HasValue || c.Vencimiento >= solicitud.Desde.Value))
            .OrderBy(c => c.Numero)
            .ToList();
        if (aRetirar.Count == 0)
            throw new DomainException("No hay cuotas pendientes desde la fecha indicada.");

        var saldo = aRetirar.Sum(c => c.Capital - c.CapitalPagado);
        if (saldo <= 0)
            throw new DomainException("El crédito no tiene saldo para reestructurar.");

        var nuevoPlazo = aRetirar.Count + solicitud.MesesExtra;
        if (nuevoPlazo <= 0)
            throw new DomainException("El nuevo plazo debe ser mayor a cero.");
        var nuevaTasa = solicitud.RecalcularInteres ? (solicitud.NuevaTasaAnual ?? TasaAnual) : TasaAnual;
        if (Math.Round(nuevaTasa, 2) != nuevaTasa)
            throw new DomainException("La tasa admite máximo 2 decimales.");

        // La tabla nueva se genera y valida ANTES de mutar: si es degenerada
        // el crédito debe quedar intacto.
        var baseFecha = fechaAplicacion.AddMonths(solicitud.MesesGracia);
        var lineas = CalculadoraCredito.TablaFrancesaConVencimientos(
            saldo, nuevaTasa, nuevoPlazo, baseFecha, esInhabil, trasladar: esInhabil is not null);
        ValidarTablaSinCuotasEnCero(lineas);

        // Foto histórica antes de retirar: términos originales + abonos.
        foreach (var vieja in aRetirar)
            _cuotasRetiradas.Add(new CuotaRetirada(vieja.Numero, vieja.Vencimiento,
                vieja.Capital, vieja.Interes, vieja.CapitalPagado, vieja.InteresPagado,
                vieja.MoraPagada, fechaAplicacion));

        // Preservar interés vencido y mora exigible de las retiradas como cargos explícitos
        var interesVencido = aRetirar.Where(c => c.Vencimiento < fechaAplicacion)
                                     .Sum(c => c.Interes - c.InteresPagado);
        var moraVencida = aRetirar.Where(c => c.Vencimiento < fechaAplicacion)
                                  .Sum(c => MoraCuota(c, fechaAplicacion));

        if (interesVencido > 0)
        {
            _cargos.Add(new CargoCredito(
                Guid.CreateVersion7(), "Interés diferido reestructura", TipoCargoCredito.InteresDiferido,
                MomentoCargoCredito.Desembolso, interesVencido));
        }

        if (moraVencida > 0)
        {
            _cargos.Add(new CargoCredito(
                Guid.CreateVersion7(), "Mora liquidada reestructura", TipoCargoCredito.MoraCuota,
                MomentoCargoCredito.Desembolso, moraVencida));
        }

        // Retira solo las reprogramadas (la foto queda en CuotasRetiradas + transacciones).
        var numerosRetirados = aRetirar.Select(c => c.Numero).ToHashSet();
        _cuotas.RemoveAll(c => c.Estado == EstadoCuota.Pendiente && numerosRetirados.Contains(c.Numero));

        var desde = _cuotas.Count > 0 ? _cuotas.Max(c => c.Numero) : 0;
        foreach (var l in lineas)
            _cuotas.Add(new CuotaCredito(desde + l.Numero, l.Vencimiento, l.Capital, l.Interes));

        _cuotas.Sort((a, b) => a.Numero.CompareTo(b.Numero));
        TasaAnual = nuevaTasa;
        PlazoMeses += solicitud.MesesExtra;
        Reestructuras++;
        RegistrarTransaccion(new TransaccionCredito(
            TipoTransaccionCredito.Reestructura, saldo, fechaAplicacion, solicitud.AprobadoPor ?? "SISTEMA"));
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CreditoReestructurado(Id, NumeroCredito, nuevoPlazo, nuevaTasa));
    }
}
