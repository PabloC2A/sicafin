using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Security;

/// <summary>
/// Roles iniciales equivalentes a user_level del legacy:
/// Gerente, Contador, Cajero. El Administrador se crea en el primer arranque
/// (ver InicializadorBaseDatos) porque requiere clave inicial.
/// </summary>
internal static class SeedRoles
{
    public static readonly (string Nombre, string Descripcion, string[] Permisos)[] Roles =
    [
        ("Gerente", "Acceso total operativo excepto administración de usuarios",
        [
            Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesAprobar,
            Permisos.ClientesCerrar, Permisos.ClientesConsultar,
            Permisos.AhorrosOperar, Permisos.AhorrosConsultar,
            Permisos.CreditosSolicitar, Permisos.CreditosAprobar,
            Permisos.CreditosDesembolsar, Permisos.CreditosConsultar,
            Permisos.ContabilidadRegistrar, Permisos.ContabilidadConsultar,
            Permisos.ReportesVer,
            Permisos.CatalogosConsultar, Permisos.CatalogosGestionar
        ]),
        ("Contador", "Operación financiera y contable sin aprobar créditos ni cerrar",
        [
            Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesConsultar,
            Permisos.AhorrosOperar, Permisos.AhorrosConsultar,
            Permisos.CreditosSolicitar, Permisos.CreditosConsultar,
            Permisos.ContabilidadRegistrar, Permisos.ContabilidadConsultar,
            Permisos.ReportesVer,
            Permisos.CatalogosConsultar
        ]),
        ("Cajero", "Ventanilla: clientes, depósitos, retiros y cobros",
        [
            Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesConsultar,
            Permisos.AhorrosOperar, Permisos.AhorrosConsultar,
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
