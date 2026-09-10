using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos;

/// <summary>
/// Traducción mínima de m_savings_product (SavingsProduct): catálogo de
/// productos de ahorro. Tasa anual nominal en % (base 365, capitalización
/// mensual: lo aplicará el módulo de Cuentas). Sin tax_group (diferido),
/// sin cargos por defecto (se ligan al operar).
/// </summary>
public sealed class ProductoAhorro : AgregadoRaiz
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public TipoProductoAhorro Tipo { get; private set; }
    public decimal TasaInteresAnual { get; private set; }
    public decimal SaldoMinimoApertura { get; private set; }
    public int? PlazoMeses { get; private set; }
    public bool Activo { get; private set; } = true;

    private ProductoAhorro() { }

    public static ProductoAhorro Crear(
        string nombre,
        TipoProductoAhorro tipo,
        decimal tasaInteresAnual,
        decimal saldoMinimoApertura = 0,
        int? plazoMeses = null,
        string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del producto es obligatorio.");
        ValidarTasa(tasaInteresAnual);
        if (saldoMinimoApertura < 0)
            throw new DomainException("El saldo mínimo no puede ser negativo.");
        if (Math.Round(saldoMinimoApertura, 2) != saldoMinimoApertura)
            throw new DomainException("El saldo mínimo admite máximo 2 decimales (USD).");
        ValidarPlazo(tipo, plazoMeses);

        var producto = new ProductoAhorro
        {
            Nombre = nombre.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Tipo = tipo,
            TasaInteresAnual = tasaInteresAnual,
            SaldoMinimoApertura = saldoMinimoApertura,
            PlazoMeses = plazoMeses,
            Activo = true
        };

        producto.AgregarEvento(new Eventos.ProductoAhorroCreado(producto.Id, producto.Nombre, producto.Tipo));
        return producto;
    }

    /// <summary>
    /// La tasa puede cambiar por política de la caja; aplica solo a
    /// operaciones futuras (las cuentas vigentes conservan su tasa pactada).
    /// </summary>
    public void ActualizarTasa(decimal nuevaTasa)
    {
        ValidarTasa(nuevaTasa);
        TasaInteresAnual = nuevaTasa;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Desactivar(string? motivo = null)
    {
        if (!Activo)
            return;

        Activo = false;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.ProductoAhorroDesactivado(Id, Nombre, motivo?.Trim()));
    }

    public void Reactivar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }

    private static void ValidarTasa(decimal tasa)
    {
        if (tasa < 0 || tasa > 100)
            throw new DomainException("La tasa anual debe estar entre 0 y 100%.");
        if (Math.Round(tasa, 2) != tasa)
            throw new DomainException("La tasa admite máximo 2 decimales.");
    }

    private static void ValidarPlazo(TipoProductoAhorro tipo, int? plazoMeses)
    {
        if (tipo == TipoProductoAhorro.PlazoFijo)
        {
            if (!plazoMeses.HasValue || plazoMeses.Value <= 0)
                throw new DomainException("El plazo fijo exige un plazo en meses mayor a cero.");
        }
        else if (plazoMeses.HasValue)
        {
            throw new DomainException($"El producto {tipo} no lleva plazo en meses.");
        }
    }
}
