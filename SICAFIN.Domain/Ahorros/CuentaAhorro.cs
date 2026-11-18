using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Cuenta de ahorros o depósito a plazo de un socio. Nace como una
/// solicitud que se aprueba y se activa (<see cref="EstadoCuentaAhorro"/>) y solo entonces admite movimientos. Guarda
/// una foto de lo pactado al solicitarse: la tasa, la retención y los términos del producto (o el ajuste que se aprobó).
/// </summary>
public sealed class CuentaAhorro : AgregadoRaiz
{
    public string NumeroCuenta { get; private set; } = null!;
    public Guid ClienteId { get; private set; }
    public Guid ProductoAhorroId { get; private set; }
    public Guid SucursalId { get; private set; }
    public decimal TasaPactada { get; private set; }

    /// <summary>Saldo corriente: el <see cref="MovimientoAhorro.SaldoPosterior"/> del último movimiento del libro.</summary>
    public decimal Saldo { get; private set; }
    public EstadoCuentaAhorro Estado { get; private set; }

    /// <summary>
    /// Día en que la cuenta empezó a operar: desde él corren el interés y el bloqueo de plazo. Mientras la solicitud no se
    /// activa guarda el día de la solicitud.
    /// </summary>
    public DateOnly FechaApertura { get; private set; }

    /// <summary>Último día cuyo interés se abonó (corte del último abono).</summary>
    public DateOnly FechaUltimoInteres { get; private set; }

    /// <summary>
    /// Interés causado y no abonado (250190 en el CUC). Se acumula cada día con el
    /// devengo y el abono lo pasa al saldo. Va sin redondear: lo que el redondeo deja de lado se conserva para el siguiente.
    /// </summary>
    public decimal InteresCausado { get; private set; }

    /// <summary>Último día devengado: el devengo siguiente corre sobre los saldos de los días posteriores.</summary>
    public DateOnly FechaUltimoDevengo { get; private set; }

    /// <summary>
    /// Solo DPF: plazo pactado en días y vencimiento calculado.
    /// Las libretas a la vista lo dejan en null.
    /// </summary>
    public int? PlazoDias { get; private set; }
    public DateOnly? FechaVencimiento { get; private set; }

    /// <summary>
    /// ¿La cuenta retiene impuesto sobre su interés? Foto del producto al
    /// solicitarse, igual que la tasa pactada; se puede apagar o encender cuenta por cuenta.
    /// </summary>
    public bool RetieneImpuesto { get; private set; }

    /// <summary>
    /// Grupo de impuesto de la retención (equiv. taxGroup). Foto del producto al solicitar: una cuenta de un producto sin
    /// retención no tiene grupo y por eso no puede retener.
    /// </summary>
    public Guid? GrupoImpuestoId { get; private set; }

    /// <summary>
    /// Términos con que se solicitó la cuenta (capitalización, abono, saldos mínimos, bloqueo, sobregiro, gravamen).
    /// Es una foto: cambiar el producto después no la toca.
    /// </summary>
    public TerminosAhorro Terminos { get; private set; } = TerminosAhorro.PorDefecto;

    public DateOnly FechaSolicitud { get; private set; }
    public DateOnly? FechaAprobacion { get; private set; }
    public string? AprobadaPor { get; private set; }
    public string? ActivadaPor { get; private set; }

    /// <summary>Día en que terminó: cierre, rechazo o retiro de la solicitud.</summary>
    public DateOnly? FechaCierre { get; private set; }

    public string? CerradaPor { get; private set; }

    /// <summary>Por qué se rechazó, se retiró o se cerró la cuenta.</summary>
    public string? MotivoCierre { get; private set; }

    /// <summary>
    /// Hasta cuándo no admite retiros (bloqueo de plazo del producto, <c>lockedInUntilDate</c>); se fija al activarse.
    /// </summary>
    public DateOnly? BloqueadaHasta { get; private set; }

    /// <summary>
    /// Inactividad de la cuenta (inactiva, dormida, abandonada), según los días que el producto fija; independiente de los
    /// bloqueos. Un depósito, un retiro o una transferencia la devuelven a normal.
    /// </summary>
    public ActividadDeCuenta Actividad { get; private set; } = ActividadDeCuenta.Normal;

    /// <summary>No admite abonos de ventanilla (depósitos) mientras esté en verdadero.</summary>
    public bool BloqueoDeCreditos { get; private set; }

    /// <summary>No admite que salga dinero por ventanilla (retiros) mientras esté en verdadero.</summary>
    public bool BloqueoDeDebitos { get; private set; }

    public string? MotivoBloqueoDeCreditos { get; private set; }

    public string? MotivoBloqueoDeDebitos { get; private set; }

    private readonly List<MovimientoAhorro> _movimientos = [];

    public IReadOnlyList<MovimientoAhorro> Movimientos => _movimientos.AsReadOnly();

    private readonly List<RetencionDeFondos> _retenciones = [];

    /// <summary>Todas las retenciones de fondos de la cuenta, vigentes y liberadas.</summary>
    public IReadOnlyList<RetencionDeFondos> Retenciones => _retenciones.AsReadOnly();

    /// <summary>Total de fondos retenidos vigentes: lo que no se puede retirar aunque haya saldo.</summary>
    public decimal FondosRetenidos => _retenciones.Where(r => r.EstaVigente).Sum(r => r.Monto);

    /// <summary>
    /// Último día en que el socio movió dinero: el depósito, el retiro o la transferencia más reciente que no fue deshecho
    /// (el interés, los cargos y los dividendos no cuentan); sin ninguno, el día de la activación. De ahí corren los días
    /// de inactividad.
    /// </summary>
    public DateOnly FechaUltimaActividad
    {
        get
        {
            var reversados = _movimientos
                .Where(m => m.ReversaMovimientoId is not null)
                .Select(m => m.ReversaMovimientoId!.Value)
                .ToHashSet();
            var ultimo = _movimientos
                .Where(m => m.Tipo is TipoMovimientoAhorro.Deposito or TipoMovimientoAhorro.Retiro
                    or TipoMovimientoAhorro.TransferenciaSalida or TipoMovimientoAhorro.TransferenciaEntrada
                    && m.ReversaMovimientoId is null && !reversados.Contains(m.Id))
                .Select(m => (DateOnly?)m.FechaValor)
                .Max();
            return ultimo is { } fecha && fecha > FechaApertura ? fecha : FechaApertura;
        }
    }

    /// <summary>La cuenta tiene créditos y débitos bloqueados.</summary>
    public bool EstaBloqueadaTotalmente => BloqueoDeCreditos && BloqueoDeDebitos;

    /// <summary>La cuenta tiene algún bloqueo.</summary>
    public bool TieneBloqueo => BloqueoDeCreditos || BloqueoDeDebitos;

    private CuentaAhorro() { }

    /// <summary>
    /// Registra la solicitud de una cuenta (<c>createNewApplicationForSubmittal</c>): queda pendiente de aprobación y no
    /// admite movimientos hasta que se apruebe y se active.
    /// </summary>
    public static CuentaAhorro Solicitar(
        string numeroCuenta,
        Guid clienteId,
        Guid productoAhorroId,
        Guid sucursalId,
        decimal tasaPactada,
        DateOnly fechaSolicitud,
        int? plazoDias = null,
        bool retieneImpuesto = false,
        Guid? grupoImpuestoId = null,
        TerminosAhorro? terminos = null)
    {
        if (string.IsNullOrWhiteSpace(numeroCuenta) || !GeneradorNumeroCuenta.EsValido(numeroCuenta.Trim(), "AHO"))
            throw new DomainException("El número de cuenta no tiene un formato válido (AHO-01-000001).");
        if (clienteId == Guid.Empty)
            throw new DomainException("El cliente es obligatorio.");
        if (productoAhorroId == Guid.Empty)
            throw new DomainException("El producto es obligatorio.");
        if (sucursalId == Guid.Empty)
            throw new DomainException("La sucursal es obligatoria.");
        if (tasaPactada < 0 || tasaPactada > 100)
            throw new DomainException("La tasa pactada debe estar entre 0 y 100%.");
        if (plazoDias.HasValue && plazoDias.Value <= 0)
            throw new DomainException("El plazo del depósito debe ser mayor a cero días.");
        if (retieneImpuesto && (grupoImpuestoId is null || grupoImpuestoId == Guid.Empty))
            throw new DomainException("Una cuenta que retiene impuesto exige su grupo de impuesto.");

        var cuenta = new CuentaAhorro
        {
            NumeroCuenta = numeroCuenta.Trim(),
            ClienteId = clienteId,
            ProductoAhorroId = productoAhorroId,
            SucursalId = sucursalId,
            TasaPactada = tasaPactada,
            Saldo = 0,
            Estado = EstadoCuentaAhorro.PendienteAprobacion,
            FechaSolicitud = fechaSolicitud,
            FechaApertura = fechaSolicitud,
            FechaUltimoInteres = fechaSolicitud,
            FechaUltimoDevengo = fechaSolicitud,
            PlazoDias = plazoDias,
            RetieneImpuesto = retieneImpuesto,
            GrupoImpuestoId = grupoImpuestoId == Guid.Empty ? null : grupoImpuestoId,
            Terminos = terminos?.Copia() ?? TerminosAhorro.PorDefecto
        };

        cuenta.AgregarEvento(new Eventos.CuentaAhorroSolicitada(cuenta.Id, cuenta.NumeroCuenta, cuenta.ClienteId));
        return cuenta;
    }

    /// <summary>
    /// Abre la cuenta de una vez: solicita, aprueba y activa el mismo día (<c>approveAndActivateApplication</c>). Es el
    /// camino de la ventanilla y del depósito a plazo, que no separan quien aprueba de quien atiende.
    /// </summary>
    public static CuentaAhorro Abrir(
        string numeroCuenta,
        Guid clienteId,
        Guid productoAhorroId,
        Guid sucursalId,
        decimal tasaPactada,
        DateOnly fechaApertura,
        int? plazoDias = null,
        bool retieneImpuesto = false,
        Guid? grupoImpuestoId = null,
        TerminosAhorro? terminos = null,
        string? usuarioId = null)
    {
        var cuenta = Solicitar(numeroCuenta, clienteId, productoAhorroId, sucursalId, tasaPactada, fechaApertura,
            plazoDias, retieneImpuesto, grupoImpuestoId, terminos);

        cuenta.LimpiarEventos();
        cuenta.Estado = EstadoCuentaAhorro.Aprobada;
        cuenta.FechaAprobacion = fechaApertura;
        cuenta.AprobadaPor = usuarioId;
        cuenta.PonerEnMarcha(fechaApertura, usuarioId);
        return cuenta;
    }

    public bool EsPlazoFijo => FechaVencimiento.HasValue;

    public bool EstaVencida(DateOnly hoy) => EsPlazoFijo && hoy >= FechaVencimiento!.Value;

    public bool EstaActiva => Estado == EstadoCuentaAhorro.Activa;

    public bool EstaPendienteAprobacion => Estado == EstadoCuentaAhorro.PendienteAprobacion;

    public bool EstaAprobada => Estado == EstadoCuentaAhorro.Aprobada;

    /// <summary>
    /// ¿Sigue abierta para el socio? Pendiente, aprobada y activa: una solicitud viva ya compromete al socio y un socio
    /// no se puede dar de baja con una cuenta a medio abrir.
    /// </summary>
    public bool EstaVigente =>
        Estado is EstadoCuentaAhorro.PendienteAprobacion or EstadoCuentaAhorro.Aprobada or EstadoCuentaAhorro.Activa;

    /// <summary>Por qué la cuenta no opera, en palabras para quien atiende; vacío si está activa.</summary>
    public string MotivoNoOpera => Estado switch
    {
        EstadoCuentaAhorro.Activa => string.Empty,
        EstadoCuentaAhorro.Cerrada => "La cuenta está cerrada; no admite operaciones.",
        EstadoCuentaAhorro.PendienteAprobacion => "La cuenta está pendiente de aprobación; no admite operaciones.",
        EstadoCuentaAhorro.Aprobada => "La cuenta está aprobada pero aún no se activa; no admite operaciones.",
        EstadoCuentaAhorro.Rechazada => "La solicitud de la cuenta fue rechazada; no admite operaciones.",
        EstadoCuentaAhorro.Desistida => "La solicitud de la cuenta fue retirada; no admite operaciones.",
        _ => "La cuenta no está activa; no admite operaciones."
    };

    /// <summary>
    /// Piso del saldo: lo más bajo que un débito puede dejar.
    /// Es el saldo mínimo
    /// requerido, si el producto lo exige, menos el sobregiro permitido, de modo que con sobregiro el piso queda por debajo
    /// de cero. Sin ninguno de los dos, el piso es cero.
    /// </summary>
    public decimal Piso =>
        (Terminos.ExigeSaldoMinimo ? Terminos.SaldoMinimoRequerido : 0m)
        - (Terminos.PermiteSobregiro ? Terminos.LimiteSobregiro : 0m);

    /// <summary>
    /// Lo que se puede retirar hoy: el saldo por encima del piso y de los fondos retenidos. Puede ser negativo si una
    /// retención con gravamen supera lo que hay.
    /// </summary>
    public decimal SaldoDisponible => Saldo - Piso - FondosRetenidos;

    /// <summary>Fecha valor del movimiento más reciente. El libro no admite un movimiento con fecha anterior a ella.</summary>
    public DateOnly? FechaUltimoMovimiento =>
        _movimientos.Count == 0 ? null : _movimientos.Max(m => m.FechaValor);

    private void ExigirActiva()
    {
        if (!EstaActiva)
            throw new DomainException(MotivoNoOpera);
    }

    /// <summary>
    /// Aprueba la solicitud (<c>approveApplication</c>). Solo la pendiente; la fecha no puede ser anterior a la de la
    /// solicitud. Quien aprueba puede ser otra persona que quien solicitó: la aprobación es el control de lo pactado.
    /// </summary>
    public void Aprobar(DateOnly fecha, string usuarioId)
    {
        ExigirEstado(EstadoCuentaAhorro.PendienteAprobacion, "aprobar");
        ExigirUsuario(usuarioId);
        if (fecha < FechaSolicitud)
            throw new DomainException(
                $"La fecha de aprobación no puede ser anterior a la de la solicitud ({FechaSolicitud:yyyy-MM-dd}).");

        Estado = EstadoCuentaAhorro.Aprobada;
        FechaAprobacion = fecha;
        AprobadaPor = usuarioId.Trim();
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CuentaAhorroAprobada(Id, NumeroCuenta));
    }

    /// <summary>Devuelve una solicitud aprobada a pendiente (<c>undoApplicationApproval</c>), antes de activarse.</summary>
    public void DeshacerAprobacion(string usuarioId)
    {
        ExigirEstado(EstadoCuentaAhorro.Aprobada, "deshacer la aprobación de");
        ExigirUsuario(usuarioId);

        Estado = EstadoCuentaAhorro.PendienteAprobacion;
        FechaAprobacion = null;
        AprobadaPor = null;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Rechaza la solicitud pendiente (<c>rejectApplication</c>). El motivo es obligatorio: es lo único que explica al
    /// socio y a la auditoría por qué no se abrió.
    /// </summary>
    public void Rechazar(DateOnly fecha, string usuarioId, string motivo) =>
        Terminar(EstadoCuentaAhorro.Rechazada, "rechazar", fecha, usuarioId, motivo,
            new Eventos.CuentaAhorroRechazada(Id, NumeroCuenta, motivo?.Trim() ?? string.Empty));

    /// <summary>El socio desiste de la solicitud pendiente (<c>applicantWithdrawsFromApplication</c>).</summary>
    public void RetirarSolicitud(DateOnly fecha, string usuarioId, string motivo) =>
        Terminar(EstadoCuentaAhorro.Desistida, "retirar", fecha, usuarioId, motivo,
            new Eventos.CuentaAhorroSolicitudRetirada(Id, NumeroCuenta, motivo?.Trim() ?? string.Empty));

    /// <summary>
    /// Activa la cuenta aprobada (<c>activate</c>): desde la fecha corren el interés y el bloqueo de plazo. El depósito de
    /// apertura y los cargos de activación los registra quien llama, ya con la cuenta activa.
    /// </summary>
    public void Activar(DateOnly fecha, string usuarioId)
    {
        ExigirActivable(fecha);
        ExigirUsuario(usuarioId);
        PonerEnMarcha(fecha, usuarioId);
    }

    /// <summary>
    /// Comprueba, sin cambiar nada, que la cuenta se puede activar en <paramref name="fecha"/>. Quien activa lo consulta
    /// antes de recibir el depósito de apertura, para que una cuenta que no está aprobada falle por su verdadero motivo.
    /// </summary>
    public void ExigirActivable(DateOnly fecha)
    {
        ExigirEstado(EstadoCuentaAhorro.Aprobada, "activar");
        if (FechaAprobacion is { } aprobada && fecha < aprobada)
            throw new DomainException(
                $"La fecha de activación no puede ser anterior a la de la aprobación ({aprobada:yyyy-MM-dd}).");
    }

    private void PonerEnMarcha(DateOnly fecha, string? usuarioId)
    {
        Estado = EstadoCuentaAhorro.Activa;
        FechaApertura = fecha;
        FechaUltimoInteres = fecha;
        FechaUltimoDevengo = fecha;
        FechaVencimiento = PlazoDias.HasValue ? fecha.AddDays(PlazoDias.Value) : null;
        BloqueadaHasta = Terminos.FinDelBloqueoDesde(fecha);
        ActivadaPor = usuarioId?.Trim();
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CuentaAhorroAbierta(Id, NumeroCuenta, ClienteId));
    }

    private void Terminar(
        EstadoCuentaAhorro destino, string verbo, DateOnly fecha, string usuarioId, string? motivo, IDominioEvento evento)
    {
        ExigirEstado(EstadoCuentaAhorro.PendienteAprobacion, verbo);
        ExigirUsuario(usuarioId);
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException($"El motivo es obligatorio para {verbo} la solicitud.");
        if (fecha < FechaSolicitud)
            throw new DomainException(
                $"La fecha no puede ser anterior a la de la solicitud ({FechaSolicitud:yyyy-MM-dd}).");

        Estado = destino;
        FechaCierre = fecha;
        CerradaPor = usuarioId.Trim();
        MotivoCierre = motivo.Trim();
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(evento);
    }

    private void ExigirEstado(EstadoCuentaAhorro esperado, string verbo)
    {
        if (Estado != esperado)
            throw new DomainException(
                $"No se puede {verbo} la cuenta {NumeroCuenta}: está {DescribirEstado(Estado)} y se exige que esté " +
                $"{DescribirEstado(esperado)}.");
    }

    private static string DescribirEstado(EstadoCuentaAhorro estado) => estado switch
    {
        EstadoCuentaAhorro.Activa => "activa",
        EstadoCuentaAhorro.Cerrada => "cerrada",
        EstadoCuentaAhorro.PendienteAprobacion => "pendiente de aprobación",
        EstadoCuentaAhorro.Aprobada => "aprobada",
        EstadoCuentaAhorro.Rechazada => "rechazada",
        EstadoCuentaAhorro.Desistida => "retirada por el solicitante",
        _ => estado.ToString()
    };

    private static void ExigirUsuario(string usuarioId)
    {
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");
    }

    /// <summary>
    /// Abono en ventanilla (<c>deposit</c>). Si la cuenta está en sobregiro, el abono repaga primero el sobregiro.
    /// </summary>
    public MovimientoAhorro Depositar(
        decimal monto,
        DateOnly fecha,
        string usuarioId,
        Guid? turnoId = null,
        Guid? medioPagoId = null,
        string? referencia = null,
        string? banco = null)
    {
        ExigirActiva();
        ExigirImporte(monto, "El monto");
        return Registrar(TipoMovimientoAhorro.Deposito, monto, fecha, usuarioId, turnoId, medioPagoId,
            referencia: referencia, banco: banco);
    }

    /// <summary>
    /// Retiro en ventanilla (<c>withdrawal</c>). No puede dejar la cuenta por debajo del piso, ni se hace antes del fin del
    /// bloqueo de plazo ni, en un depósito a plazo, antes de su vencimiento.
    /// </summary>
    public MovimientoAhorro Retirar(
        decimal monto,
        DateOnly fecha,
        string usuarioId,
        Guid? turnoId = null,
        Guid? medioPagoId = null,
        string? referencia = null,
        string? banco = null)
    {
        ExigirActiva();
        ExigirImporte(monto, "El monto");
        ExigirRetirable(fecha);

        return Registrar(TipoMovimientoAhorro.Retiro, monto, fecha, usuarioId, turnoId, medioPagoId,
            referencia: referencia, banco: banco);
    }

    /// <summary>
    /// Que salga dinero de la cuenta: un depósito a plazo no se retira antes de su vencimiento y el bloqueo de plazo del
    /// producto tampoco permite retiros antes de su fin.
    /// </summary>
    private void ExigirRetirable(DateOnly fecha)
    {
        if (EsPlazoFijo && fecha < FechaVencimiento!.Value)
            throw new DomainException(FormattableString.Invariant($"El depósito a plazo vence el {FechaVencimiento:dd/MM/yyyy}; no admite retiros anticipados."));
        if (BloqueadaHasta is { } bloqueadaHasta && fecha < bloqueadaHasta)
            throw new DomainException(
                FormattableString.Invariant($"La cuenta no admite retiros hasta el {bloqueadaHasta:dd/MM/yyyy} (bloqueo de plazo del producto)."));
    }

    /// <summary>
    /// Saca de esta cuenta el dinero de una transferencia a otra cuenta de ahorro. Sigue las reglas de un retiro (activa,
    /// piso, fondos retenidos, bloqueo de débitos y de plazo) sin caja ni medio de pago. La operación une este movimiento
    /// con el que recibe la otra cuenta, sus asientos y las comisiones de retiro. Un depósito a plazo no transfiere.
    /// </summary>
    public MovimientoAhorro TransferirSalida(
        decimal monto, DateOnly fecha, string usuarioId, Guid operacionId, string? descripcion = null)
    {
        ExigirActiva();
        ExigirImporte(monto, "El monto de la transferencia");
        ExigirNoEsPlazoFijoParaTransferir();
        ExigirRetirable(fecha);

        return Registrar(TipoMovimientoAhorro.TransferenciaSalida, monto, fecha, usuarioId,
            descripcion: descripcion, operacionId: operacionId);
    }

    /// <summary>
    /// Recibe en esta cuenta el dinero de una transferencia de otra cuenta de ahorro. Sigue las reglas de un depósito
    /// (activa, bloqueo de créditos); un depósito a plazo no recibe transferencias.
    /// </summary>
    public MovimientoAhorro RecibirTransferencia(
        decimal monto, DateOnly fecha, string usuarioId, Guid operacionId, string? descripcion = null)
    {
        ExigirActiva();
        ExigirImporte(monto, "El monto de la transferencia");
        ExigirNoEsPlazoFijoParaTransferir();

        return Registrar(TipoMovimientoAhorro.TransferenciaEntrada, monto, fecha, usuarioId,
            descripcion: descripcion, operacionId: operacionId);
    }

    private void ExigirNoEsPlazoFijoParaTransferir()
    {
        if (EsPlazoFijo)
            throw new DomainException(
                $"La cuenta {NumeroCuenta} es un depósito a plazo: no admite transferencias.");
    }

    /// <summary>
    /// Devenga el interés de los días posteriores al último devengado, hasta <paramref name="hasta"/>. Cada día cuenta
    /// sobre el saldo que la cuenta tuvo al cierre de ese día (saldo diario). Devuelve lo que hay que asentar: la diferencia
    /// de los importes redondeados, para que lo devengado y lo abonado cuadren al centavo. Si el día ya está devengado,
    /// no hace nada y devuelve cero, así que volver a correr el mismo día no duplica el interés.
    /// </summary>
    public decimal Devengar(DateOnly hasta)
    {
        if (hasta <= FechaUltimoDevengo)
            return 0m;
        ExigirActiva();

        var causadoAnterior = InteresCausado;
        var diario = TasaPactada / (100m * Terminos.DiasDelAnio);
        var reversados = _movimientos
            .Where(m => m.ReversaMovimientoId is not null)
            .Select(m => m.ReversaMovimientoId!.Value)
            .ToHashSet();
        var movimientos = _movimientos
            .Where(m => !reversados.Contains(m.Id) && m.ReversaMovimientoId is null)
            .OrderBy(m => m.FechaValor)
            .ToList();
        var indice = 0;
        var saldo = 0m;
        var devengado = 0m;

        // El saldo de cada día es la suma firmada de los movimientos con fecha valor hasta ese día. Un saldo en sobregiro no
        // devenga: el interés solo corre sobre dinero del socio.
        for (var dia = FechaUltimoDevengo; dia < hasta; )
        {
            dia = dia.AddDays(1);
            while (indice < movimientos.Count && movimientos[indice].FechaValor <= dia)
            {
                var movimiento = movimientos[indice++];
                saldo += movimiento.Tipo.EsCredito() ? movimiento.Monto : -movimiento.Monto;
            }
            if (saldo > 0 && saldo >= Terminos.SaldoMinimoParaInteres)
                devengado += saldo * diario;
        }

        InteresCausado = causadoAnterior + devengado;
        FechaUltimoDevengo = hasta;
        ModificadoEn = DateTime.UtcNow;
        return Redondeo.ADosDecimales(InteresCausado) - Redondeo.ADosDecimales(causadoAnterior);
    }

    /// <summary>
    /// Abona al saldo el interés causado hasta <paramref name="corte"/>. La fecha del abono es la de la corrida
    /// (<paramref name="fechaAbono"/>) y no la del corte, porque el libro no admite fechas anteriores a su último movimiento.
    /// Devuelve null si no hay interés que abonar; el corte avanza igual, así no se vuelve a abonar ese periodo.
    /// </summary>
    public MovimientoAhorro? Abonar(DateOnly corte, DateOnly fechaAbono, string usuarioId, Guid? operacionId = null)
    {
        ExigirActiva();
        if (corte <= FechaUltimoInteres)
            throw new DomainException("La fecha de corte debe ser posterior al último interés.");
        if (corte > FechaUltimoDevengo)
            throw new DomainException("El interés debe devengarse hasta el corte antes de abonarse.");

        var monto = Redondeo.ADosDecimales(InteresCausado);
        var movimiento = monto > 0
            ? Registrar(TipoMovimientoAhorro.Interes, monto, fechaAbono, usuarioId, operacionId: operacionId)
            : null;
        InteresCausado -= monto;
        FechaUltimoInteres = corte;
        return movimiento;
    }

    /// <summary>
    /// Cobra mantenimiento o inactividad al ahorro. Como todo débito, respeta el piso.
    /// </summary>
    public MovimientoAhorro AplicarCargo(
        decimal monto, DateOnly fecha, string usuarioId, string? concepto = null, Guid? operacionId = null)
    {
        ExigirActiva();
        ExigirImporte(monto, "El cargo");
        return Registrar(TipoMovimientoAhorro.Cargo, monto, fecha, usuarioId, descripcion: concepto,
            operacionId: operacionId);
    }

    /// <summary>
    /// ¿El movimiento ya fue deshecho? Se sabe porque existe un renglón del libro que lo referencia: el movimiento
    /// original nunca se modifica.
    /// </summary>
    public bool EstaReversado(Guid movimientoId) => _movimientos.Any(m => m.ReversaMovimientoId == movimientoId);

    /// <summary>
    /// Comprueba que un movimiento se puede deshacer y lo devuelve. Un error de digitación se corrige el mismo día,
    /// antes de que el interés lo cuente; después de eso se corrige con una operación compensatoria. Falla con el motivo.
    /// </summary>
    public MovimientoAhorro ExigirDeshacible(Guid movimientoId)
    {
        ExigirActiva();
        if (EsPlazoFijo)
            throw new DomainException("Un depósito a plazo no admite deshacer movimientos.");

        var original = _movimientos.FirstOrDefault(m => m.Id == movimientoId)
            ?? throw new DomainException("El movimiento no pertenece a esta cuenta.");
        if (original.Tipo is TipoMovimientoAhorro.TransferenciaSalida or TipoMovimientoAhorro.TransferenciaEntrada)
            throw new DomainException(
                "Una transferencia no se deshace por un solo lado; haga otra transferencia en sentido contrario.");
        if (original.Tipo is not (TipoMovimientoAhorro.Deposito or TipoMovimientoAhorro.Retiro))
            throw new DomainException("Solo se deshacen depósitos y retiros.");
        if (EstaReversado(original.Id))
            throw new DomainException("El movimiento ya fue deshecho.");
        // El interés de un día usa los movimientos con fecha valor hasta ese día, y el devengo de una cuenta nueva arranca el
        // día siguiente a la apertura: mientras no se haya devengado ningún día, nada ha contado el movimiento.
        if (FechaUltimoDevengo > FechaApertura && original.FechaValor <= FechaUltimoDevengo)
            throw new DomainException(
                $"El movimiento del {original.FechaValor:yyyy-MM-dd} ya cuenta en el interés devengado hasta el " +
                $"{FechaUltimoDevengo:yyyy-MM-dd}; corríjalo con una operación compensatoria.");
        if (original.OperacionId is { } operacion
            && _movimientos.Any(m => m.Id != original.Id && m.OperacionId == operacion))
            throw new DomainException(
                "La operación del movimiento cobró otros conceptos (comisiones); no se puede deshacer solo el principal.");

        return original;
    }

    /// <summary>
    /// Deshace un depósito o un retiro con un renglón nuevo de sentido contrario, en la fecha operativa: el libro no se
    /// reescribe. Respeta lo mismo que cualquier débito: deshacer un depósito no puede dejar la cuenta bajo el piso.
    /// </summary>
    public MovimientoAhorro Deshacer(Guid movimientoId, DateOnly fecha, string usuarioId, string motivo)
    {
        var original = ExigirDeshacible(movimientoId);
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("El motivo es obligatorio para deshacer un movimiento.");

        var tipo = original.Tipo == TipoMovimientoAhorro.Deposito
            ? TipoMovimientoAhorro.ReversoDeposito
            : TipoMovimientoAhorro.ReversoRetiro;
        return Registrar(tipo, original.Monto, fecha, usuarioId, original.TurnoId, original.MedioPagoId,
            descripcion: motivo, referencia: original.Referencia, banco: original.Banco,
            reversaMovimientoId: original.Id);
    }

    /// <summary>Retención SRI sobre el interés: descuenta con rastro y respeta el piso.</summary>
    public MovimientoAhorro AplicarRetencion(decimal monto, DateOnly fecha, string usuarioId, Guid? operacionId = null)
    {
        ExigirActiva();
        ExigirImporte(monto, "La retención");
        return Registrar(TipoMovimientoAhorro.Retencion, monto, fecha, usuarioId, operacionId: operacionId);
    }

    /// <summary>
    /// Asienta un movimiento en el libro. Es el único punto que mueve el saldo: calcula el saldo corriente y la parte de
    /// sobregiro, exige que un débito no deje la cuenta por debajo del piso y que la fecha no retroceda. Como toda
    /// operación se fecha en el día operativo, el libro se lee en el orden en que ocurrió.
    /// </summary>
    private MovimientoAhorro Registrar(
        TipoMovimientoAhorro tipo,
        decimal monto,
        DateOnly fecha,
        string usuarioId,
        Guid? turnoId = null,
        Guid? medioPagoId = null,
        string? descripcion = null,
        string? referencia = null,
        string? banco = null,
        Guid? operacionId = null,
        Guid? reversaMovimientoId = null,
        bool sinSaldoMinimo = false)
    {
        ExigirUsuario(usuarioId);
        ExigirSinBloqueo(tipo);
        if (fecha < FechaApertura)
            throw new DomainException(
                $"La fecha del movimiento no puede ser anterior a la activación de la cuenta ({FechaApertura:yyyy-MM-dd}).");
        if (FechaUltimoMovimiento is { } ultimo && fecha < ultimo)
            throw new DomainException(
                $"La fecha del movimiento no puede ser anterior al último movimiento de la cuenta ({ultimo:yyyy-MM-dd}).");

        var anterior = Saldo;
        var credito = tipo.EsCredito();
        var posterior = credito ? anterior + monto : anterior - monto;
        // La retención de impuesto es del sistema y sale del interés que se acaba de abonar: los fondos retenidos no la
        // pueden frenar, o un gravamen detendría el abono de interés de todo el lote.
        // Retirar todo el saldo (al cerrar o al abandonar) no se limita por el saldo mínimo requerido, sí por los fondos
        // retenidos.
        var piso = tipo == TipoMovimientoAhorro.Retencion
            ? Piso
            : (sinSaldoMinimo ? Math.Min(Piso, 0m) : Piso) + FondosRetenidos;
        if (!credito && posterior < piso)
            throw new DomainException(MensajeSaldoInsuficiente(tipo));

        var sobregiro = SobregiroDe(tipo, anterior, monto);

        var movimiento = new MovimientoAhorro(tipo, monto, fecha, posterior, sobregiro, usuarioId.Trim(),
            operacionId ?? Guid.CreateVersion7(), turnoId, medioPagoId, descripcion, referencia, banco,
            reversaMovimientoId);
        _movimientos.Add(movimiento);
        Saldo = posterior;
        if (tipo is TipoMovimientoAhorro.Deposito or TipoMovimientoAhorro.Retiro or TipoMovimientoAhorro.TransferenciaSalida
            or TipoMovimientoAhorro.TransferenciaEntrada or TipoMovimientoAhorro.Dividendo
            && Actividad is ActividadDeCuenta.Inactiva or ActividadDeCuenta.Dormida)
            Actividad = ActividadDeCuenta.Normal;
        ModificadoEn = DateTime.UtcNow;
        return movimiento;
    }

    /// <summary>
    /// Parte de un renglón que es sobregiro, dado el saldo antes de aplicarlo. Al abono le toca lo que repaga de un saldo
    /// negativo; al débito, lo que lo lleva por debajo de cero. Lo que queda sobre el cero no es sobregiro. Es la misma
    /// regla que aplica el libro y que usa la contabilidad para repartir el asiento antes de mover el dinero.
    /// </summary>
    public static decimal SobregiroDe(TipoMovimientoAhorro tipo, decimal saldoAnterior, decimal monto) =>
        tipo.EsCredito()
            ? Math.Min(monto, Math.Max(-saldoAnterior, 0m))
            : monto - Math.Min(monto, Math.Max(saldoAnterior, 0m));

    private string MensajeSaldoInsuficiente(TipoMovimientoAhorro tipo)
    {
        var operacion = tipo switch
        {
            TipoMovimientoAhorro.Cargo => "el cargo",
            TipoMovimientoAhorro.Retencion => "la retención",
            TipoMovimientoAhorro.ReversoDeposito => "deshacer el depósito",
            TipoMovimientoAhorro.TransferenciaSalida => "la transferencia",
            _ => "el retiro"
        };
        var retenidos = FondosRetenidos > 0m ? $", fondos retenidos {FondosRetenidos:N2}" : string.Empty;
        return $"Saldo insuficiente para {operacion} (disponible {Math.Max(SaldoDisponible, 0m):N2}{retenidos}).";
    }

    /// <summary>
    /// Un bloqueo frena las operaciones de ventanilla: los abonos (depósito y deshacer un retiro) con el bloqueo de créditos y
    /// la salida de dinero (retiro y deshacer un depósito) con el de débitos. El interés, los cargos y la retención de
    /// impuesto son del sistema y no se frenan.
    /// </summary>
    private void ExigirSinBloqueo(TipoMovimientoAhorro tipo)
    {
        var esVentanilla = tipo is TipoMovimientoAhorro.Deposito or TipoMovimientoAhorro.Retiro
            or TipoMovimientoAhorro.ReversoDeposito or TipoMovimientoAhorro.ReversoRetiro
            or TipoMovimientoAhorro.TransferenciaSalida or TipoMovimientoAhorro.TransferenciaEntrada
            or TipoMovimientoAhorro.Dividendo;
        if (!esVentanilla)
            return;

        if (tipo.EsCredito() && BloqueoDeCreditos)
            throw new DomainException(
                $"La cuenta {NumeroCuenta} tiene los créditos bloqueados ({MotivoBloqueoDeCreditos}); no admite abonos.");
        if (!tipo.EsCredito() && BloqueoDeDebitos)
            throw new DomainException(
                $"La cuenta {NumeroCuenta} tiene los débitos bloqueados ({MotivoBloqueoDeDebitos}); no admite retiros ni transferencias.");
    }

    /// <summary>Importe de un movimiento: positivo y con como máximo dos decimales (USD).</summary>
    private static void ExigirImporte(decimal monto, string sujeto)
    {
        if (monto <= 0)
            throw new DomainException($"{sujeto} debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException($"{sujeto} admite máximo 2 decimales (USD).");
    }

    /// <summary>Largo máximo del motivo de un bloqueo o de una retención de fondos.</summary>
    public const int LongitudMaximaMotivo = 100;

    /// <summary>
    /// Bloquea la cuenta activa (<c>block</c>, <c>blockCredits</c> y <c>blockDebits</c>). Cada alcance exige que ese bloqueo
    /// no esté ya puesto; el total bloquea lo que falte. El motivo es obligatorio.
    /// </summary>
    public void Bloquear(AlcanceDeBloqueo alcance, string motivo, string usuarioId)
    {
        ExigirActiva();
        ExigirUsuario(usuarioId);
        var razon = ExigirMotivo(motivo, "el bloqueo");
        ExigirAlcance(alcance);

        switch (alcance)
        {
            case AlcanceDeBloqueo.Creditos when BloqueoDeCreditos:
                throw new DomainException($"La cuenta {NumeroCuenta} ya tiene los créditos bloqueados.");
            case AlcanceDeBloqueo.Debitos when BloqueoDeDebitos:
                throw new DomainException($"La cuenta {NumeroCuenta} ya tiene los débitos bloqueados.");
            case AlcanceDeBloqueo.Total when EstaBloqueadaTotalmente:
                throw new DomainException($"La cuenta {NumeroCuenta} ya está bloqueada totalmente.");
        }

        if (alcance is AlcanceDeBloqueo.Creditos or AlcanceDeBloqueo.Total && !BloqueoDeCreditos)
        {
            BloqueoDeCreditos = true;
            MotivoBloqueoDeCreditos = razon;
        }

        if (alcance is AlcanceDeBloqueo.Debitos or AlcanceDeBloqueo.Total && !BloqueoDeDebitos)
        {
            BloqueoDeDebitos = true;
            MotivoBloqueoDeDebitos = razon;
        }

        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CuentaAhorroBloqueada(Id, NumeroCuenta, alcance, razon));
    }

    /// <summary>
    /// Quita un bloqueo (<c>unblock</c>, <c>unblockCredits</c> y <c>unblockDebits</c>). Exige que ese bloqueo exista: el de
    /// créditos, el de débitos o, para el total, los dos.
    /// </summary>
    public void Desbloquear(AlcanceDeBloqueo alcance, string usuarioId)
    {
        ExigirActiva();
        ExigirUsuario(usuarioId);
        ExigirAlcance(alcance);

        switch (alcance)
        {
            case AlcanceDeBloqueo.Creditos when !BloqueoDeCreditos:
                throw new DomainException($"La cuenta {NumeroCuenta} no tiene los créditos bloqueados.");
            case AlcanceDeBloqueo.Debitos when !BloqueoDeDebitos:
                throw new DomainException($"La cuenta {NumeroCuenta} no tiene los débitos bloqueados.");
            case AlcanceDeBloqueo.Total when !EstaBloqueadaTotalmente:
                throw new DomainException($"La cuenta {NumeroCuenta} no está bloqueada totalmente.");
        }

        if (alcance is AlcanceDeBloqueo.Creditos or AlcanceDeBloqueo.Total)
        {
            BloqueoDeCreditos = false;
            MotivoBloqueoDeCreditos = null;
        }

        if (alcance is AlcanceDeBloqueo.Debitos or AlcanceDeBloqueo.Total)
        {
            BloqueoDeDebitos = false;
            MotivoBloqueoDeDebitos = null;
        }

        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CuentaAhorroDesbloqueada(Id, NumeroCuenta, alcance));
    }

    /// <summary>
    /// Retiene fondos de la cuenta activa (<c>holdAmount</c>): no mueven el saldo, bajan lo disponible. Sin gravamen no
    /// puede superar lo disponible; con gravamen la cuenta debe haberlo pactado y la suma de los gravámenes vigentes no
    /// puede superar el límite pactado. La fecha no puede ser anterior a la activación ni al último movimiento.
    /// </summary>
    public RetencionDeFondos RetenerFondos(
        decimal monto, string motivo, bool gravamen, DateOnly fecha, string usuarioId)
    {
        ExigirActiva();
        ExigirUsuario(usuarioId);
        ExigirImporte(monto, "El monto a retener");
        var razon = ExigirMotivo(motivo, "la retención");
        if (fecha < FechaApertura)
            throw new DomainException(
                $"La fecha de la retención no puede ser anterior a la activación de la cuenta ({FechaApertura:yyyy-MM-dd}).");
        if (FechaUltimoMovimiento is { } ultimo && fecha < ultimo)
            throw new DomainException(
                $"La fecha de la retención no puede ser anterior al último movimiento de la cuenta ({ultimo:yyyy-MM-dd}).");

        if (gravamen)
        {
            if (!Terminos.PermiteGravamen)
                throw new DomainException("La cuenta no pactó gravamen: no admite retener fondos como gravamen.");
            var gravado = _retenciones.Where(r => r.EstaVigente && r.Gravamen).Sum(r => r.Monto);
            if (gravado + monto > Terminos.LimiteGravamen)
                throw new DomainException(
                    $"El gravamen supera el límite de la cuenta ({Terminos.LimiteGravamen:N2}); ya hay {gravado:N2} gravados.");
        }
        else if (monto > SaldoDisponible)
        {
            throw new DomainException(
                $"El monto a retener ({monto:N2}) supera lo disponible ({Math.Max(SaldoDisponible, 0m):N2}).");
        }

        var retencion = new RetencionDeFondos(monto, razon, gravamen, fecha, usuarioId.Trim());
        _retenciones.Add(retencion);
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.FondosDeCuentaRetenidos(Id, NumeroCuenta, retencion.Id, monto, gravamen));
        return retencion;
    }

    /// <summary>Libera una retención vigente (<c>releaseAmount</c>); una retención se libera una sola vez.</summary>
    public RetencionDeFondos LiberarFondos(Guid retencionId, DateOnly fecha, string usuarioId)
    {
        ExigirActiva();
        ExigirUsuario(usuarioId);

        var retencion = _retenciones.FirstOrDefault(r => r.Id == retencionId)
            ?? throw new DomainException("La retención no pertenece a esta cuenta.");
        if (!retencion.EstaVigente)
            throw new DomainException("La retención ya fue liberada.");
        if (fecha < retencion.Fecha)
            throw new DomainException(
                $"La fecha de la liberación no puede ser anterior a la de la retención ({retencion.Fecha:yyyy-MM-dd}).");

        retencion.Liberar(fecha, usuarioId.Trim());
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.FondosDeCuentaLiberados(Id, NumeroCuenta, retencion.Id, retencion.Monto));
        return retencion;
    }

    private static string ExigirMotivo(string motivo, string de)
    {
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException($"El motivo de {de} es obligatorio.");
        var limpio = motivo.Trim();
        if (limpio.Length > LongitudMaximaMotivo)
            throw new DomainException($"El motivo de {de} no puede superar {LongitudMaximaMotivo} caracteres.");
        return limpio;
    }

    private static void ExigirAlcance(AlcanceDeBloqueo alcance)
    {
        if (!Enum.IsDefined(alcance))
            throw new DomainException("El alcance del bloqueo no es válido.");
    }

    /// <summary>
    /// Enciende o apaga la retención de esta cuenta. Solo aplica al interés que
    /// se abone desde ahora. Encenderla exige que la cuenta tenga grupo de impuesto: el producto con el que se abrió
    /// tenía que retener.
    /// </summary>
    public void ConfigurarRetencion(bool retieneImpuesto)
    {
        ExigirActiva();
        if (retieneImpuesto && GrupoImpuestoId is null)
            throw new DomainException(
                "La cuenta no tiene grupo de impuesto porque su producto no retiene; no puede retener.");

        RetieneImpuesto = retieneImpuesto;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Pasa la cuenta a inactiva (<c>setSubStatusInactive</c>): la usa el proceso nocturno cuando el producto sigue la
    /// inactividad y la cuenta superó los días sin movimiento. Solo una cuenta activa que está normal.
    /// </summary>
    public void MarcarInactiva()
    {
        ExigirActiva();
        if (Actividad != ActividadDeCuenta.Normal)
            throw new DomainException($"La cuenta {NumeroCuenta} ya no está en actividad normal; no puede pasar a inactiva.");

        Actividad = ActividadDeCuenta.Inactiva;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>Pasa la cuenta inactiva a dormida (<c>setSubStatusDormant</c>).</summary>
    public void MarcarDormida()
    {
        ExigirActiva();
        if (Actividad != ActividadDeCuenta.Inactiva)
            throw new DomainException($"La cuenta {NumeroCuenta} no está inactiva; no puede pasar a dormida.");

        Actividad = ActividadDeCuenta.Dormida;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Abandona la cuenta dormida (<c>escheat</c>): su saldo pasa entero al pasivo por cuentas inactivas con un movimiento
    /// <see cref="TipoMovimientoAhorro.Abandono"/> y la cuenta se cierra. El interés causado se abona antes (el proceso lo
    /// hace); una cuenta con fondos retenidos o en sobregiro no se abandona. Devuelve el movimiento, o null si no tenía saldo.
    /// </summary>
    public MovimientoAhorro? Abandonar(DateOnly fecha, string usuarioId, Guid? operacionId = null)
    {
        ExigirActiva();
        ExigirUsuario(usuarioId);
        if (Actividad != ActividadDeCuenta.Dormida)
            throw new DomainException($"La cuenta {NumeroCuenta} no está dormida; no puede abandonarse.");
        if (FondosRetenidos > 0)
            throw new DomainException(
                $"La cuenta {NumeroCuenta} tiene fondos retenidos ({FondosRetenidos:N2}); no puede abandonarse.");
        if (Saldo < 0)
            throw new DomainException($"La cuenta {NumeroCuenta} está en sobregiro; no puede abandonarse.");
        if (Redondeo.ADosDecimales(InteresCausado) != 0)
            throw new DomainException(
                $"La cuenta {NumeroCuenta} tiene interés causado sin abonar; abónelo antes de abandonarla.");

        var movimiento = Saldo > 0
            ? Registrar(TipoMovimientoAhorro.Abandono, Saldo, fecha, usuarioId, operacionId: operacionId,
                descripcion: "Saldo de cuenta abandonada", sinSaldoMinimo: true)
            : null;

        Estado = EstadoCuentaAhorro.Cerrada;
        Actividad = ActividadDeCuenta.Abandonada;
        FechaCierre = fecha;
        CerradaPor = usuarioId.Trim();
        MotivoCierre = "Cuenta abandonada por inactividad";
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CuentaAhorroCerrada(Id, NumeroCuenta));
        return movimiento;
    }

    /// <summary>
    /// Retira todo el saldo para cerrar la cuenta (<c>close</c> con <c>withdrawBalance</c>): un retiro de ventanilla por el
    /// saldo entero, sin comisión de retiro y sin el saldo mínimo requerido. Respeta el bloqueo de débitos y de plazo; con
    /// fondos retenidos o sin saldo positivo se rechaza.
    /// </summary>
    public MovimientoAhorro RetirarSaldoParaCerrar(
        DateOnly fecha,
        string usuarioId,
        Guid? turnoId = null,
        Guid? medioPagoId = null,
        string? referencia = null,
        string? banco = null)
    {
        ExigirActiva();
        if (FondosRetenidos > 0)
            throw new DomainException(
                $"La cuenta tiene fondos retenidos ({FondosRetenidos:N2}); libérelos antes de cerrarla.");
        if (Saldo <= 0)
            throw new DomainException("La cuenta no tiene saldo que retirar.");
        ExigirRetirable(fecha);

        return Registrar(TipoMovimientoAhorro.Retiro, Saldo, fecha, usuarioId, turnoId, medioPagoId,
            descripcion: "Retiro del saldo al cerrar la cuenta", referencia: referencia, banco: banco,
            sinSaldoMinimo: true);
    }

    /// <summary>
    /// Acredita el excedente de los aportes del socio (<c>DIVIDEND_PAYOUT</c>): un crédito sin caja. Respeta el bloqueo de
    /// créditos y una cuenta inactiva o dormida vuelve a ser normal. Un depósito a plazo no recibe dividendos.
    /// </summary>
    public MovimientoAhorro AcreditarDividendo(
        decimal monto, DateOnly fecha, string usuarioId, Guid operacionId, string? descripcion = null)
    {
        ExigirActiva();
        ExigirImporte(monto, "El dividendo");
        if (EsPlazoFijo)
            throw new DomainException($"La cuenta {NumeroCuenta} es un depósito a plazo: no recibe dividendos.");

        return Registrar(TipoMovimientoAhorro.Dividendo, monto, fecha, usuarioId,
            descripcion: descripcion, operacionId: operacionId);
    }

    /// <summary>
    /// Cierra la cuenta activa (<c>close</c>): sin saldo, no antes de su activación ni de su último movimiento.
    /// </summary>
    public void Cerrar(DateOnly fecha, string usuarioId, string? motivo = null)
    {
        ExigirActiva();
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario que cierra es obligatorio.");
        if (fecha < FechaApertura)
            throw new DomainException(
                $"La fecha de cierre no puede ser anterior a la activación de la cuenta ({FechaApertura:yyyy-MM-dd}).");
        if (FechaUltimoMovimiento is { } ultimo && fecha < ultimo)
            throw new DomainException(
                $"La fecha de cierre no puede ser anterior al último movimiento de la cuenta ({ultimo:yyyy-MM-dd}).");
        if (Saldo != 0)
            throw new DomainException($"La cuenta tiene saldo ({Saldo:N2}); retírelo antes de cerrarla.");
        if (FondosRetenidos > 0)
            throw new DomainException(
                $"La cuenta tiene fondos retenidos ({FondosRetenidos:N2}); libérelos antes de cerrarla.");
        if (TieneBloqueo)
            throw new DomainException("La cuenta está bloqueada; desbloquéela antes de cerrarla.");
        if (Redondeo.ADosDecimales(InteresCausado) != 0)
            throw new DomainException(
                $"La cuenta tiene interés causado sin abonar ({Redondeo.ADosDecimales(InteresCausado):N2}); abónelo antes de cerrarla.");

        Estado = EstadoCuentaAhorro.Cerrada;
        FechaCierre = fecha;
        CerradaPor = usuarioId.Trim();
        MotivoCierre = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CuentaAhorroCerrada(Id, NumeroCuenta));
    }
}
