using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos;

/// <summary>
/// Traducción mínima de m_share_product (ShareProduct): certificados de
/// aportación de la caja (equiv. CERT*.DBF del legacy: el socio compra
/// certificados de valor nominal fijo). En USD, sin mercado secundario.
/// </summary>
public sealed class ProductoAporte : AgregadoRaiz
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public decimal ValorNominal { get; private set; }
    public int MinimoCertificados { get; private set; }
    public bool Activo { get; private set; } = true;

    private ProductoAporte() { }

    public static ProductoAporte Crear(
        string nombre,
        decimal valorNominal,
        int minimoCertificados = 1,
        string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del producto es obligatorio.");
        if (valorNominal <= 0)
            throw new DomainException("El valor nominal debe ser mayor a cero.");
        if (Math.Round(valorNominal, 2) != valorNominal)
            throw new DomainException("El valor nominal admite máximo 2 decimales (USD).");
        if (minimoCertificados < 1)
            throw new DomainException("El mínimo de certificados debe ser al menos 1.");

        var producto = new ProductoAporte
        {
            Nombre = nombre.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            ValorNominal = valorNominal,
            MinimoCertificados = minimoCertificados,
            Activo = true
        };

        producto.AgregarEvento(new Eventos.ProductoAporteCreado(producto.Id, producto.Nombre));
        return producto;
    }

    public void ActualizarValor(decimal nuevoValor)
    {
        if (nuevoValor <= 0)
            throw new DomainException("El valor nominal debe ser mayor a cero.");
        if (Math.Round(nuevoValor, 2) != nuevoValor)
            throw new DomainException("El valor nominal admite máximo 2 decimales (USD).");

        ValorNominal = nuevoValor;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Desactivar(string? motivo = null)
    {
        if (!Activo)
            return;

        Activo = false;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.ProductoAporteDesactivado(Id, Nombre, motivo?.Trim()));
    }

    public void Reactivar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }
}
