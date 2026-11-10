using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Clientes;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Seeds;
using SICAFIN.Infrastructure.Security;

namespace SICAFIN.Infrastructure;

/// <summary>
/// Crea el esquema (si no existe), la sucursal única de configuración, los
/// roles base y el usuario administrador inicial. Idempotente: seguro
/// ejecutarlo en cada arranque.
/// </summary>
public static class InicializadorBaseDatos
{
    public const string NombreSucursalUnica = "Oficina Matriz";
    public const string CodigoAdmin = "admin";

    public static async Task InicializarAsync(
        SicafinDbContext context,
        string claveAdmin,
        ICifradorClaves? cifrador = null,
        CancellationToken ct = default)
    {
        // Esquema versionado: migraciones en producción, EnsureCreated solo
        // cuando no hay migraciones (tests / primer arranque sin diseño).
        if (context.Database.GetMigrations().Any())
            await context.Database.MigrateAsync(ct);
        else
            await context.Database.EnsureCreatedAsync(ct);

        await context.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);

        var sucursal = await context.Sucursales
            .FirstOrDefaultAsync(s => s.Codigo == OficinaUnica.CodigoSucursal, ct);
        if (sucursal is null)
        {
            sucursal = Sucursal.Crear(NombreSucursalUnica, OficinaUnica.CodigoSucursal);
            await context.Sucursales.AddAsync(sucursal, ct);
            await context.SaveChangesAsync(ct);
        }

        await SeedRoles.AsegurarAsync(context, ct);
        await AsegurarSemillasOperativasAsync(context, ct);

        var admin = await context.Usuarios
            .FirstOrDefaultAsync(u => u.Codigo == CodigoAdmin, ct);
        if (admin is null)
        {
            if (string.IsNullOrWhiteSpace(claveAdmin) || claveAdmin.Length < 6)
                throw new InvalidOperationException(
                    "Debe proveer una clave inicial de al menos 6 caracteres para el usuario admin.");

            var rolAdmin = await context.Roles.FirstOrDefaultAsync(r => r.Nombre == "Administrador", ct)
                ?? throw new InvalidOperationException("El rol 'Administrador' debe existir previamente.");

            cifrador ??= new CifradorClavesPbkdf2();
            var (hash, salt) = cifrador.CrearHash(claveAdmin);
            await context.Usuarios.AddAsync(
                Usuario.Crear(CodigoAdmin, "Administrador del sistema", hash, salt, rolAdmin.Id), ct);
            await context.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Semillas operativas idempotentes (catálogos Nivel 0 + plan contable SEPS
    /// + período contable actual). Usadas por F6 (precondición de negocio) y por
    /// <see cref="InicializarAsync"/> (pruebas y primer arranque completo).
    /// </summary>
    public static async Task AsegurarSemillasOperativasAsync(
        SicafinDbContext context,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        await SeedCatalogos.AsegurarAsync(context, ct);
        await SeedPeriodoContable.AsegurarPeriodoActualAsync(context, ct);
        await HabilitacionDeProductos.ReconciliarAsync(context, ct);
    }
}
