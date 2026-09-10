using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes;

public sealed class Sucursal : EntidadBase
{
    public string Nombre { get; private set; } = null!;
    public string Codigo { get; private set; } = null!;
    public Direccion? Direccion { get; private set; }
    public bool Activa { get; private set; }

    /// <summary>
    /// Jerarquía m_office: null = matriz. Hoy solo existe la 01;
    /// el árbol queda listo si la caja abre agencias.
    /// </summary>
    public Guid? PadreId { get; private set; }
    public bool EsMatriz => PadreId is null;

    private Sucursal() { }

    public static Sucursal Crear(string nombre, string codigo, Direccion? direccion = null, Guid? padreId = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre de la sucursal es obligatorio.");

        if (string.IsNullOrWhiteSpace(codigo))
            throw new DomainException("El código de la sucursal es obligatorio.");

        var sucursal = new Sucursal
        {
            Nombre = nombre.Trim(),
            Codigo = codigo.Trim(),
            Direccion = direccion,
            Activa = true
        };
        sucursal.SubordinarA(padreId);
        return sucursal;
    }

    public void Desactivar()
    {
        Activa = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void SubordinarA(Guid? padreId)
    {
        if (padreId.HasValue && padreId.Value == Id)
            throw new DomainException("La sucursal no puede ser su propia madre.");

        PadreId = padreId;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Actualizar(string nombre, Direccion? direccion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre de la sucursal es obligatorio.");

        Nombre = nombre.Trim();
        Direccion = direccion;
        ModificadoEn = DateTime.UtcNow;
    }
}
