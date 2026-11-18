using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Aportes;

/// <summary>
/// Cuenta de certificados de aportación de un socio. Guarda foto del valor nominal vigente a la apertura.
/// </summary>
public sealed class CuentaAporte : AgregadoRaiz
{
    public string NumeroCuenta { get; private set; } = null!;
    public Guid ClienteId { get; private set; }
    public Guid ProductoAporteId { get; private set; }
    public Guid SucursalId { get; private set; }
    public decimal ValorNominal { get; private set; }
    public int Certificados { get; private set; }
    public EstadoCuentaAporte Estado { get; private set; }
    public DateOnly FechaApertura { get; private set; }
    private readonly List<MovimientoAporte> _movimientos = [];

    public IReadOnlyList<MovimientoAporte> Movimientos => _movimientos.AsReadOnly();

    private CuentaAporte() { }

    public decimal Total => Certificados * ValorNominal;
    public bool EstaActiva => Estado == EstadoCuentaAporte.Activa;
    /// <summary>Excedentes acreditados pendientes de pago/capitalización.</summary>
    public decimal ExcedentePorPagar { get; private set; }

    public static CuentaAporte Abrir(
        string numeroCuenta,
        Guid clienteId,
        Guid productoAporteId,
        Guid sucursalId,
        decimal valorNominal,
        DateOnly fechaApertura)
    {
        if (string.IsNullOrWhiteSpace(numeroCuenta) || !Common.GeneradorNumeroCuenta.EsValido(numeroCuenta.Trim(), "APO"))
            throw new DomainException("El número de cuenta no tiene un formato válido (APO-01-000001).");
        if (clienteId == Guid.Empty)
            throw new DomainException("El cliente es obligatorio.");
        if (productoAporteId == Guid.Empty)
            throw new DomainException("El producto es obligatorio.");
        if (sucursalId == Guid.Empty)
            throw new DomainException("La sucursal es obligatoria.");
        if (valorNominal <= 0)
            throw new DomainException("El valor nominal debe ser mayor a cero.");
        if (Math.Round(valorNominal, 2) != valorNominal)
            throw new DomainException("El valor nominal admite máximo 2 decimales (USD).");

        var cuenta = new CuentaAporte
        {
            NumeroCuenta = numeroCuenta.Trim(),
            ClienteId = clienteId,
            ProductoAporteId = productoAporteId,
            SucursalId = sucursalId,
            ValorNominal = valorNominal,
            Certificados = 0,
            Estado = EstadoCuentaAporte.Activa,
            FechaApertura = fechaApertura
        };

        cuenta.AgregarEvento(new Eventos.CuentaAporteAbierta(cuenta.Id, cuenta.NumeroCuenta, cuenta.ClienteId));
        return cuenta;
    }

    private void ExigirActiva()
    {
        if (!EstaActiva)
            throw new DomainException("La cuenta está cerrada; no admite operaciones.");
    }

    public void Comprar(int certificados, string usuarioId, Guid? turnoId = null, Guid? medioPagoId = null, string? referencia = null, string? banco = null, DateOnly? fechaValor = null)
    {
        ExigirActiva();
        var movimiento = new MovimientoAporte(
            TipoMovimientoAporte.Compra, certificados, ValorNominal, usuarioId, turnoId, medioPagoId, referencia, banco, fechaValor);
        _movimientos.Add(movimiento);
        Certificados += certificados;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Cierra devolviendo el total aportado (el handler mueve el efectivo).
    /// </summary>
    public decimal Cerrar(string usuarioId, DateOnly? fechaValor = null)
    {
        ExigirActiva();
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario que cierra es obligatorio.");
        if (ExcedentePorPagar > 0)
            throw new DomainException("La cuenta tiene excedentes por pagar; páguelos antes de cerrarla.");

        var total = Total;
        if (Certificados > 0)
        {
            _movimientos.Add(new MovimientoAporte(
                TipoMovimientoAporte.Devolucion, Certificados, ValorNominal, usuarioId.Trim(), fechaValor: fechaValor));
            Certificados = 0;
        }
        Estado = EstadoCuentaAporte.Cerrada;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CuentaAporteCerrada(Id, NumeroCuenta, total));
        return total;
    }

    /// <summary>
    /// Acredita el excedente anual (decisión de asamblea): no crea certificados,
    /// queda por pagar hasta que ventanilla lo entrega o capitaliza.
    /// </summary>
    public void AcreditarDividendo(decimal monto, string usuarioId, int ejercicio = 0, DateOnly? fechaValor = null)
    {
        ExigirActiva();
        if (monto <= 0)
            throw new DomainException("El dividendo debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El dividendo admite máximo 2 decimales (USD).");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");

        // Movimiento de dinero: 1 × monto (Total == monto).
        _movimientos.Add(new MovimientoAporte(
            TipoMovimientoAporte.Dividendo, 1, monto, usuarioId.Trim(), fechaValor: fechaValor, ejercicio: ejercicio));
        ExcedentePorPagar += monto;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.DividendoAcreditado(Id, NumeroCuenta, monto, ejercicio));
    }

    /// <summary>Paga (o capitaliza) el excedente acreditado por ventanilla.
    /// Deja movimiento de pago para que el excedente cuadre.</summary>
    public decimal PagarDividendo(string usuarioId, DateOnly? fechaValor = null)
    {
        ExigirActiva();
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");
        if (ExcedentePorPagar <= 0)
            throw new DomainException("La cuenta no tiene excedentes por pagar.");

        var monto = ExcedentePorPagar;
        _movimientos.Add(new MovimientoAporte(TipoMovimientoAporte.PagoDividendo, 1, monto, usuarioId.Trim(), fechaValor: fechaValor));
        ExcedentePorPagar = 0;
        ModificadoEn = DateTime.UtcNow;
        return monto;
    }
}

