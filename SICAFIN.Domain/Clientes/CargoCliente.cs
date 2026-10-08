using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Traducción de m_client_charge (ClientCharge): un cargo del catálogo
/// aplicado a un cliente (cuota de afiliación, inscripción, multa).
/// Guarda foto de Nombre/Monto/EsMulta al aplicar (lo pactado no cambia
/// aunque el catálogo cambie después). Los abonos van en la cinta
/// (equiv. m_client_transaction); el reparto multi-cargo
/// (m_client_charge_paid_by) es Fase 2: hoy cada pago es a un solo cargo.
/// </summary>
public sealed class CargoCliente : AgregadoRaiz
{
    public Guid ClienteId { get; private set; }
    public Guid CargoId { get; private set; }
    public string Nombre { get; private set; } = null!;
    public decimal Monto { get; private set; }
    public bool EsMulta { get; private set; }
    public DateOnly? FechaVencimiento { get; private set; }
    public decimal MontoPagado { get; private set; }
    public decimal MontoExonerado { get; private set; }
    public EstadoCargoCliente Estado { get; private set; }
    /// <summary>Motivo de anulación (auditoría: anular exige motivo).</summary>
    public string? MotivoAnulacion { get; private set; }
    private readonly List<AbonoCargo> _abonos = [];

    public IReadOnlyList<AbonoCargo> Abonos => _abonos.AsReadOnly();

    private CargoCliente() { }

    public static CargoCliente Aplicar(
        Guid clienteId,
        Guid cargoId,
        string nombre,
        decimal monto,
        bool esMulta,
        DateOnly? fechaVencimiento = null)
    {
        if (clienteId == Guid.Empty)
            throw new DomainException("El cliente es obligatorio.");
        if (cargoId == Guid.Empty)
            throw new DomainException("El cargo del catálogo es obligatorio.");
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del cargo es obligatorio.");
        if (monto <= 0)
            throw new DomainException("El monto debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto admite máximo 2 decimales (USD).");

        var aplicado = new CargoCliente
        {
            ClienteId = clienteId,
            CargoId = cargoId,
            Nombre = nombre.Trim(),
            Monto = monto,
            EsMulta = esMulta,
            FechaVencimiento = fechaVencimiento,
            MontoPagado = 0,
            MontoExonerado = 0,
            Estado = EstadoCargoCliente.Pendiente
        };

        aplicado.AgregarEvento(new Eventos.CargoAplicado(
            aplicado.Id, aplicado.ClienteId, aplicado.CargoId, aplicado.Monto));
        return aplicado;
    }

    public decimal SaldoPendiente => Monto - MontoPagado - MontoExonerado;
    public bool EstaPendiente => Estado == EstadoCargoCliente.Pendiente;

    /// <summary>Cobra dinero. Si cubre el saldo, marca Pagado.</summary>
    public void Pagar(decimal monto, Guid medioPagoId, string usuarioId, Guid? turnoId = null, string? referencia = null, string? banco = null, DateOnly? fechaValor = null)
    {
        if (!EstaPendiente)
            throw new DomainException($"El cargo está {Estado}; no admite pagos.");
        if (monto <= 0 || monto > SaldoPendiente)
            throw new DomainException(
                $"El pago debe estar entre 0.01 y el saldo pendiente ({SaldoPendiente:N2}).");

        _abonos.Add(new AbonoCargo(TipoAbonoCargo.Pago, monto, medioPagoId, usuarioId, turnoId, null, referencia, banco, fechaValor));
        MontoPagado += monto;
        ModificadoEn = DateTime.UtcNow;

        if (SaldoPendiente == 0)
        {
            Estado = EstadoCargoCliente.Pagado;
            AgregarEvento(new Eventos.CargoPagado(Id, ClienteId, Monto));
        }
    }

    /// <summary>Perdona total o parcialmente. Motivo obligatorio (auditoría).</summary>
    public void Exonerar(decimal monto, string motivo, Guid medioPagoId, string usuarioId, DateOnly? fechaValor = null)
    {
        if (!EstaPendiente)
            throw new DomainException($"El cargo está {Estado}; no admite exoneración.");
        if (monto <= 0 || monto > SaldoPendiente)
            throw new DomainException(
                $"La exoneración debe estar entre 0.01 y el saldo pendiente ({SaldoPendiente:N2}).");

        _abonos.Add(new AbonoCargo(TipoAbonoCargo.Exoneracion, monto, medioPagoId, usuarioId, null, motivo, fechaValor: fechaValor));
        MontoExonerado += monto;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CargoExonerado(Id, ClienteId, monto, motivo.Trim()));

        if (SaldoPendiente == 0)
            Estado = EstadoCargoCliente.Exonerado;
    }

    /// <summary>Solo cargos intactos (sin pagos ni exoneraciones).</summary>
    public void Anular(string motivo)
    {
        if (!EstaPendiente)
            throw new DomainException($"El cargo está {Estado}; no se puede anular.");
        if (MontoPagado > 0 || MontoExonerado > 0)
            throw new DomainException("El cargo tiene abonos; no se puede anular.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("La anulación exige motivo.");

        Estado = EstadoCargoCliente.Anulado;
        MotivoAnulacion = motivo.Trim();
        ModificadoEn = DateTime.UtcNow;
    }
}

