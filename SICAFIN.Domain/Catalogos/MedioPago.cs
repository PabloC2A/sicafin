using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de m_payment_type (PaymentType): Efectivo, Transferencia, Cheque...
/// Sin code_name ni system_defined: todo es gestionable.
/// </summary>
public sealed class MedioPago : EntidadBase
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public bool EsEfectivo { get; private set; }
    public int Orden { get; private set; }
    public bool Activo { get; private set; } = true;

    private MedioPago() { }

    public static MedioPago Crear(string nombre, bool esEfectivo, int orden = 0, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del medio de pago es obligatorio.");
        if (orden < 0)
            throw new DomainException("El orden no puede ser negativo.");

        return new MedioPago
        {
            Nombre = nombre.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            EsEfectivo = esEfectivo,
            Orden = orden,
            Activo = true
        };
    }

    public void Desactivar()
    {
        Activo = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Reactivar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }
}
