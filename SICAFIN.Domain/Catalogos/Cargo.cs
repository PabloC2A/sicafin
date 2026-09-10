using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción mínima de m_charge (Charge): definición del cargo base
/// (ej. Inscripción $5, Multa inasistencia $2). Monto fijo en USD.
/// Sin impuestos, sin GLAccount FK (el puente contable es MapeoContable),
/// sin frecuencias de Fineract (Fase 2 con Créditos si se necesitan).
/// La aplicación del cargo a un cliente (m_client_charge) es Fase 2.
/// </summary>
public sealed class Cargo : EntidadBase
{
    public string Nombre { get; private set; } = null!;
    public decimal Monto { get; private set; }
    public AplicaCargoA AplicaA { get; private set; }
    public MomentoCargo Momento { get; private set; }
    public bool EsMulta { get; private set; }
    public string? Descripcion { get; private set; }
    public bool Activo { get; private set; } = true;

    private Cargo() { }

    public static Cargo Crear(
        string nombre,
        decimal monto,
        AplicaCargoA aplicaA,
        MomentoCargo momento,
        bool esMulta = false,
        string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del cargo es obligatorio.");
        if (monto <= 0)
            throw new DomainException("El monto del cargo debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto del cargo admite máximo 2 decimales (USD).");

        return new Cargo
        {
            Nombre = nombre.Trim(),
            Monto = monto,
            AplicaA = aplicaA,
            Momento = momento,
            EsMulta = esMulta,
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Activo = true
        };
    }

    public void Actualizar(decimal monto, string? descripcion = null)
    {
        if (monto <= 0)
            throw new DomainException("El monto del cargo debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto del cargo admite máximo 2 decimales (USD).");

        Monto = monto;
        if (descripcion is not null)
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        ModificadoEn = DateTime.UtcNow;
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
