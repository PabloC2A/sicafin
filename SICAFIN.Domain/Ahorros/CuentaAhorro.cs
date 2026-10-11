using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Traducción de m_savings_account (SavingsAccount): cuenta de ahorros o depósito a plazo de un socio. Nace como una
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
    public decimal Saldo { get; private set; }
    public EstadoCuentaAhorro Estado { get; private set; }

    /// <summary>
    /// Día en que la cuenta empezó a operar: desde él corren el interés y el bloqueo de plazo. Mientras la solicitud no se
    /// activa guarda el día de la solicitud.
    /// </summary>
    public DateOnly FechaApertura { get; private set; }

    public DateOnly FechaUltimoInteres { get; private set; }

    /// <summary>
    /// Solo DPF: plazo pactado en días y vencimiento calculado.
    /// Las libretas a la vista lo dejan en null.
    /// </summary>
    public int? PlazoDias { get; private set; }
    public DateOnly? FechaVencimiento { get; private set; }

    /// <summary>
    /// ¿La cuenta retiene impuesto sobre su interés? (equiv. withHoldTax de SavingsAccount). Foto del producto al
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
    /// Es una foto: cambiar el producto después no la toca (<c>SavingsAccount.java:398-460</c>).
    /// </summary>
    public TerminosAhorro Terminos { get; private set; } = TerminosAhorro.PorDefecto;

    public DateOnly FechaSolicitud { get; private set; }
    public DateOnly? FechaAprobacion { get; private set; }
    public string? AprobadaPor { get; private set; }
    public string? ActivadaPor { get; private set; }

    /// <summary>Día en que terminó: cierre, rechazo o retiro de la solicitud (como <c>closedOnDate</c> de Fineract).</summary>
    public DateOnly? FechaCierre { get; private set; }

    public string? CerradaPor { get; private set; }

    /// <summary>Por qué se rechazó, se retiró o se cerró la cuenta.</summary>
    public string? MotivoCierre { get; private set; }

    /// <summary>
    /// Hasta cuándo no admite retiros (bloqueo de plazo del producto, <c>lockedInUntilDate</c>); se fija al activarse.
    /// </summary>
    public DateOnly? BloqueadaHasta { get; private set; }

    private readonly List<MovimientoAhorro> _movimientos = [];

    public IReadOnlyList<MovimientoAhorro> Movimientos => _movimientos.AsReadOnly();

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
    /// socio y a la auditoría por qué no se abrió (Fineract lo deja opcional).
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

    public void Depositar(decimal monto, string usuarioId, Guid? turnoId = null, Guid? medioPagoId = null, string? referencia = null, string? banco = null, DateOnly? fechaValor = null)
    {
        ExigirActiva();
        var movimiento = new MovimientoAhorro(TipoMovimientoAhorro.Deposito, monto, usuarioId, turnoId, medioPagoId, null, referencia, banco, fechaValor: fechaValor);
        _movimientos.Add(movimiento);
        Saldo += monto;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Retirar(decimal monto, string usuarioId, Guid? turnoId = null, Guid? medioPagoId = null, string? referencia = null, string? banco = null, DateOnly? fechaValor = null, DateOnly? fechaHoy = null)
    {
        ExigirActiva();
        var hoy = fechaHoy ?? (fechaValor ?? DateOnly.FromDateTime(DateTime.Now));
        if (EsPlazoFijo && hoy < FechaVencimiento!.Value)
            throw new DomainException($"El depósito a plazo vence el {FechaVencimiento:dd/MM/yyyy}; no admite retiros anticipados.");
        if (BloqueadaHasta is { } bloqueadaHasta && hoy < bloqueadaHasta)
            throw new DomainException(
                $"La cuenta no admite retiros hasta el {bloqueadaHasta:dd/MM/yyyy} (bloqueo de plazo del producto).");
        if (monto > Saldo)
            throw new DomainException($"Saldo insuficiente ({Saldo:N2}).");

        var movimiento = new MovimientoAhorro(TipoMovimientoAhorro.Retiro, monto, usuarioId, turnoId, medioPagoId, null, referencia, banco, fechaValor: fechaValor);
        _movimientos.Add(movimiento);
        Saldo -= monto;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Capitaliza el interés ya calculado al corte (ver CalculadoraInteres).
    /// </summary>
    public void AplicarInteres(decimal monto, DateOnly fechaCorte, string usuarioId, DateOnly? fechaValor = null)
    {
        ExigirActiva();
        if (monto <= 0)
            throw new DomainException("El interés debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El interés admite máximo 2 decimales (USD).");
        if (fechaCorte <= FechaUltimoInteres)
            throw new DomainException("La fecha de corte debe ser posterior al último interés.");

        _movimientos.Add(new MovimientoAhorro(TipoMovimientoAhorro.Interes, monto, usuarioId, fechaValor: fechaValor));
        Saldo += monto;
        FechaUltimoInteres = fechaCorte;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Cobra mantenimiento/inactividad al ahorro (equiv. SavingsAccountCharge).
    /// Patrón Template: valida, mueve, deja rastro. Exige saldo.
    /// </summary>
    public void AplicarCargo(decimal monto, string usuarioId, string? concepto = null, DateOnly? fechaValor = null)
    {
        ExigirActiva();
        if (monto <= 0)
            throw new DomainException("El cargo debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El cargo admite máximo 2 decimales (USD).");
        if (monto > Saldo)
            throw new DomainException($"Saldo insuficiente para el cargo ({Saldo:N2}).");

        _movimientos.Add(new MovimientoAhorro(TipoMovimientoAhorro.Cargo, monto, usuarioId, descripcion: concepto, fechaValor: fechaValor));
        Saldo -= monto;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>Retención SRI sobre el interés: descuenta saldo con rastro.</summary>
    public void AplicarRetencion(decimal monto, string usuarioId, DateOnly? fechaValor = null)
    {
        ExigirActiva();
        if (monto <= 0)
            throw new DomainException("La retención debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("La retención admite máximo 2 decimales (USD).");
        if (monto > Saldo)
            throw new DomainException($"Saldo insuficiente para la retención ({Saldo:N2}).");

        _movimientos.Add(new MovimientoAhorro(TipoMovimientoAhorro.Retencion, monto, usuarioId, fechaValor: fechaValor));
        Saldo -= monto;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Enciende o apaga la retención de esta cuenta (equiv. updateWithHoldTax de Fineract). Solo aplica al interés que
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
        if (_movimientos.Count > 0 && _movimientos.Max(m => m.FechaValor) is var ultimo && fecha < ultimo)
            throw new DomainException(
                $"La fecha de cierre no puede ser anterior al último movimiento de la cuenta ({ultimo:yyyy-MM-dd}).");
        if (Saldo != 0)
            throw new DomainException($"La cuenta tiene saldo ({Saldo:N2}); retírelo antes de cerrarla.");

        Estado = EstadoCuentaAhorro.Cerrada;
        FechaCierre = fecha;
        CerradaPor = usuarioId.Trim();
        MotivoCierre = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CuentaAhorroCerrada(Id, NumeroCuenta));
    }
}
