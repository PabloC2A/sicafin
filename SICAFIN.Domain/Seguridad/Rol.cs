using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Seguridad;

public sealed class Rol : EntidadBase
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    private readonly List<string> _permisos = [];

    public IReadOnlyList<string> Permisos => _permisos.AsReadOnly();
    public bool Activo { get; private set; }

    private Rol() { }

    public static Rol Crear(string nombre, IEnumerable<string> permisos, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del rol es obligatorio.");

        var lista = NormalizarPermisos(permisos);

        var rol = new Rol
        {
            Nombre = nombre.Trim(),
            Descripcion = descripcion?.Trim(),
            Activo = true
        };
        rol._permisos.AddRange(lista);
        return rol;
    }

    public bool TienePermiso(string permiso) =>
        Activo && Permisos.Contains(permiso, StringComparer.OrdinalIgnoreCase);

    public void ConcederPermisos(IEnumerable<string> permisos)
    {
        var nuevos = NormalizarPermisos(permisos).Except(_permisos, StringComparer.OrdinalIgnoreCase).ToArray();
        if (nuevos.Length == 0) return;
        _permisos.AddRange(nuevos);
        ModificadoEn = DateTime.UtcNow;
    }

    private static List<string> NormalizarPermisos(IEnumerable<string> permisos)
    {
        var lista = permisos.Select(p => p.Trim()).Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (lista.Count == 0) throw new DomainException("El rol debe tener al menos un permiso.");
        var conocidos = Seguridad.Permisos.Todos().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var desconocido = lista.FirstOrDefault(p => !conocidos.Contains(p));
        if (desconocido is not null) throw new DomainException($"El permiso '{desconocido}' no existe en el catálogo.");
        return lista;
    }

    public void Desactivar()
    {
        Activo = false;
        ModificadoEn = DateTime.UtcNow;
    }
}

