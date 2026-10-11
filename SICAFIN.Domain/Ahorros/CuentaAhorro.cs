using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Traducción de m_savings_account (SavingsAccount): cuenta de ahorros o
/// depósito a plazo de un cliente. Guarda foto de la tasa pactada.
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
    /// abrirse, igual que la tasa pactada; se puede apagar o encender cuenta por cuenta.
    /// </summary>
    public bool RetieneImpuesto { get; private set; }

    /// <summary>
    /// Grupo de impuesto de la retención (equiv. taxGroup). Foto del producto al abrir: una cuenta de un producto sin
    /// retención no tiene grupo y por eso no puede retener.
    /// </summary>
    public Guid? GrupoImpuestoId { get; private set; }

    /// <summary>
    /// Términos del producto al abrirse la cuenta (capitalización, abono, saldos mínimos, bloqueo, sobregiro, gravamen).
    /// Es una foto: cambiar el producto después no la toca (<c>SavingsAccount.java:398-460</c>).
    /// </summary>
    public TerminosAhorro Terminos { get; private set; } = TerminosAhorro.PorDefecto;

    private readonly List<MovimientoAhorro> _movimientos = [];

    public IReadOnlyList<MovimientoAhorro> Movimientos => _movimientos.AsReadOnly();

    private CuentaAhorro() { }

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
            Estado = EstadoCuentaAhorro.Activa,
            FechaApertura = fechaApertura,
            FechaUltimoInteres = fechaApertura,
            PlazoDias = plazoDias,
            FechaVencimiento = plazoDias.HasValue ? fechaApertura.AddDays(plazoDias.Value) : null,
            RetieneImpuesto = retieneImpuesto,
            GrupoImpuestoId = grupoImpuestoId == Guid.Empty ? null : grupoImpuestoId,
            Terminos = terminos?.Copia() ?? TerminosAhorro.PorDefecto
        };

        cuenta.AgregarEvento(new Eventos.CuentaAhorroAbierta(cuenta.Id, cuenta.NumeroCuenta, cuenta.ClienteId));
        return cuenta;
    }

    public bool EsPlazoFijo => FechaVencimiento.HasValue;

    public bool EstaVencida(DateOnly hoy) => EsPlazoFijo && hoy >= FechaVencimiento!.Value;

    public bool EstaActiva => Estado == EstadoCuentaAhorro.Activa;

    private void ExigirActiva()
    {
        if (!EstaActiva)
            throw new DomainException("La cuenta está cerrada; no admite operaciones.");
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
        if (EsPlazoFijo)
        {
            var hoy = fechaHoy ?? (fechaValor ?? DateOnly.FromDateTime(DateTime.Now));
            if (hoy < FechaVencimiento!.Value)
                throw new DomainException($"El depósito a plazo vence el {FechaVencimiento:dd/MM/yyyy}; no admite retiros anticipados.");
        }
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

    public void Cerrar(string usuarioId)
    {
        ExigirActiva();
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario que cierra es obligatorio.");
        if (Saldo != 0)
            throw new DomainException($"La cuenta tiene saldo ({Saldo:N2}); retírelo antes de cerrarla.");

        Estado = EstadoCuentaAhorro.Cerrada;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CuentaAhorroCerrada(Id, NumeroCuenta));
    }
}


