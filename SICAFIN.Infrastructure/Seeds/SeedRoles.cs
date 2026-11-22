using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Seeds;

/// <summary>
/// Roles estructurales iniciales del sistema (Administrador, Gerente, Contador, Cajero).
/// Catálogo canónico único utilizado por la infraestructura de inicialización y el bootstrap.
/// </summary>
public static class SeedRoles
{
    private static readonly string[] PermisosInicio =
        [Permisos.InicioInstitucional, Permisos.InicioMayoresAhorros, Permisos.InicioSupervisionCaja];
    private static readonly HashSet<string> PermisosAdministradorAnterior = Permisos.Todos()
        .Except(PermisosInicio, StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Compatibilidad del administrador completo anterior a separar los permisos de Inicio.
    /// Conserva roles personalizados, administradores restringidos y roles desactivados.</summary>
    public static bool ActualizarAdministradorAnterior(Rol rol)
    {
        if (!rol.Activo || rol.Nombre != "Administrador"
            || !PermisosAdministradorAnterior.IsSubsetOf(rol.Permisos)
            || PermisosInicio.All(rol.TienePermiso)) return false;
        rol.ConcederPermisos(PermisosInicio);
        rol.EstablecerModificadoPor("sistema-inicio");
        return true;
    }
    public static readonly (string Nombre, string Descripcion, string[] Permisos)[] Roles =
    [
        ("Administrador", "Acceso total al sistema", [.. Permisos.Todos()]),
        ("Gerente", "Acceso total operativo excepto administración de usuarios",
        [
            Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesAprobar,
            Permisos.ClientesCerrar, Permisos.ClientesConsultar,
            Permisos.AhorrosOperar, Permisos.AhorrosConsultar, Permisos.AhorrosAprobar, Permisos.AhorrosCorregir,
            Permisos.AhorrosBloquear,
            Permisos.CreditosSolicitar, Permisos.CreditosAprobar,
            Permisos.CreditosDesembolsar, Permisos.CreditosConsultar,
            Permisos.ContabilidadRegistrar, Permisos.ContabilidadConsultar,
            Permisos.ReportesVer, Permisos.InicioInstitucional,
            Permisos.CatalogosConsultar, Permisos.CatalogosGestionar
        ]),
        ("Contador", "Operación financiera y contable sin aprobar créditos ni cerrar",
        [
            Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesConsultar,
            Permisos.AhorrosOperar, Permisos.AhorrosConsultar,
            Permisos.CreditosSolicitar, Permisos.CreditosConsultar,
            Permisos.ContabilidadRegistrar, Permisos.ContabilidadConsultar,
            Permisos.ReportesVer, Permisos.InicioInstitucional,
            Permisos.CatalogosConsultar
        ]),
        ("Cajero", "Ventanilla: clientes, depósitos, retiros y cobros",
        [
            Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesConsultar,
            Permisos.AhorrosOperar, Permisos.AhorrosConsultar, Permisos.AhorrosCorregir,
            Permisos.CreditosConsultar,
            Permisos.ReportesVer,
            Permisos.CatalogosConsultar
        ])
    ];

    public static async Task AsegurarAsync(SicafinDbContext context, CancellationToken ct = default)
    {
        foreach (var (nombre, descripcion, permisos) in Roles)
        {
            var existente = await context.Roles.SingleOrDefaultAsync(r => r.Nombre == nombre, ct);
            if (existente is null)
                await context.Roles.AddAsync(Rol.Crear(nombre, permisos, descripcion), ct);
            else ActualizarAdministradorAnterior(existente);
        }

        await context.SaveChangesAsync(ct);
    }
}
