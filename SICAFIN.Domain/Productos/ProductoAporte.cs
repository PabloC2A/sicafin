using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos;

/// <summary>
/// Certificados de aportación de la caja: el socio compra certificados de valor nominal fijo. En USD, sin mercado
/// secundario.
/// </summary>
public sealed class ProductoAporte : AgregadoRaiz
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public decimal ValorNominal { get; private set; }
    public int MinimoCertificados { get; private set; }
    /// <summary>
    /// Un producto nuevo no opera hasta que se habilita, lo que exige que tenga los roles contables requeridos.
    /// </summary>
    public bool Activo { get; private set; }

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
            Activo = false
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

    /// <summary>
    /// Habilita el producto para abrir cuentas y comprar certificados. Quien lo invoca verifica antes que el producto tenga
    /// los roles contables requeridos.
    /// </summary>
    public void Habilitar()
    {
        if (Activo)
            return;

        Activo = true;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.ProductoAporteHabilitado(Id, Nombre));
    }
}
