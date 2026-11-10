using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Persistence.Contabilidad;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// El paso de mes abre el período dentro de la misma unidad de trabajo que la operación. Un lote contabiliza muchas
/// cuentas en esa unidad: la segunda tiene que ver el período que la primera acaba de abrir, no crear otro igual
/// (índice único año+mes) ni fallar al guardar.
/// </summary>
public sealed class PeriodoRepositorioTests
{
    [Fact]
    public async Task UnPeriodoAgregadoSinGuardar_LoVeLaMismaUnidadDeTrabajo()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.Database.MigrateAsync();
            var repositorio = new PeriodoRepositorio(contexto);

            Assert.Null(await repositorio.ObtenerAsync(2026, 11));

            await repositorio.AgregarAsync(PeriodoContable.Crear(2026, 11));
            var visto = await repositorio.ObtenerAsync(2026, 11);

            Assert.NotNull(visto);
            Assert.Equal(11, visto!.Mes);
            Assert.Null(await repositorio.ObtenerAsync(2026, 12));
        });
    }

    [Fact]
    public async Task ObtenerUltimo_DevuelveElDeMayorAnioYMes()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.Database.MigrateAsync();
            var repositorio = new PeriodoRepositorio(contexto);
            Assert.Null(await repositorio.ObtenerUltimoAsync());

            foreach (var (anio, mes) in new[] { (2026, 11), (2025, 12), (2026, 3) })
                await repositorio.AgregarAsync(PeriodoContable.Crear(anio, mes));
            await contexto.SaveChangesAsync();

            var ultimo = await repositorio.ObtenerUltimoAsync();

            Assert.NotNull(ultimo);
            Assert.Equal((2026, 11), (ultimo!.Anio, ultimo.Mes));
        });
    }
}
