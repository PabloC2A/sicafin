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
            var existe = await context.Roles.AnyAsync(r => r.Nombre == nombre, ct);
            if (!existe)
                await context.Roles.AddAsync(Rol.Crear(nombre, permisos, descripcion), ct);
        }

        await context.SaveChangesAsync(ct);
    }
}
