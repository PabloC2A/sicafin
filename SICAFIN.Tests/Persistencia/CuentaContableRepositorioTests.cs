using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Persistence.Contabilidad;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Una cuenta que algo usa para asentar no se desactiva: además de los mapeos, la cuenta de ingreso propia de un cargo
/// y las cuentas de los tramos de impuesto. Sin esto, desactivar una cuenta que todavía no tiene movimientos dejaba
/// cada cobro del cargo rechazado («la cuenta no está activa») y con él el cierre diario.
/// </summary>
public sealed class CuentaContableRepositorioTests
{
    [Fact]
    public async Task LaCuentaDeIngresoDeUnCargo_CuentaComoAsignada()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.Database.MigrateAsync();
            var repositorio = new CuentaContableRepositorio(contexto);
            Assert.False(await repositorio.EstaAsignadaAMapeoAsync("5.4.90.05.15"));

            contexto.Cargos.Add(Cargo.Crear("Comisión de retiro", 1m, AplicaCargoA.Ahorro, MomentoCargo.Retiro,
                cuentaIngresoCodigo: "5.4.90.05.15"));
            await contexto.SaveChangesAsync();

            Assert.True(await repositorio.EstaAsignadaAMapeoAsync("5.4.90.05.15"));
            Assert.True(await repositorio.EstaAsignadaAMapeoAsync(" 5.4.90.05.15 ".Trim()));
            Assert.False(await repositorio.EstaAsignadaAMapeoAsync("5.4.90.05.20"));
        });
    }

    [Fact]
    public async Task LasCuentasDeUnTramoDeImpuesto_CuentanComoAsignadas()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.Database.MigrateAsync();
            var repositorio = new CuentaContableRepositorio(contexto);

            var grupo = GrupoImpuesto.Crear("GRUPO PRUEBA");
            grupo.AgregarTramo("Tarifa", 2m, new DateOnly(2026, 1, 1), null, "4.1.01.15.05", "2.5.05.10");
            contexto.GruposImpuestos.Add(grupo);
            await contexto.SaveChangesAsync();

            Assert.True(await repositorio.EstaAsignadaAMapeoAsync("4.1.01.15.05"));
            Assert.True(await repositorio.EstaAsignadaAMapeoAsync("2.5.05.10"));
            Assert.False(await repositorio.EstaAsignadaAMapeoAsync("2.5.05.20"));
        });
    }
}
