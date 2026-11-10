using Microsoft.EntityFrameworkCore;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Persistence.Contabilidad;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Numeración de asientos: varios asientos en una misma unidad de trabajo (apertura con depósito y cargo de activación,
/// lote de interés) deben recibir números consecutivos aun cuando sea la primera operación de una base nueva.
/// </summary>
public sealed class AsientoRepositorioTests
{
    private static readonly int[] Esperados = [1, 2, 3];

    [Fact]
    public async Task VariosNumerosEnLaMismaUnidadDeTrabajo_SobreUnaBaseSinSecuencia_SonConsecutivos()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var contexto = new SicafinDbContext(options))
            {
                await contexto.Database.MigrateAsync();
                var repositorio = new AsientoRepositorio(contexto);

                var numeros = new[]
                {
                    await repositorio.SiguienteNumeroAsync(),
                    await repositorio.SiguienteNumeroAsync(),
                    await repositorio.SiguienteNumeroAsync()
                };

                Assert.Equal(Esperados, numeros);
                await contexto.SaveChangesAsync();
            }

            // La secuencia quedó guardada: una unidad de trabajo nueva sigue desde donde quedó.
            await using var otro = new SicafinDbContext(options);
            var siguiente = await new AsientoRepositorio(otro).SiguienteNumeroAsync();
            Assert.Equal(4, siguiente);
        });
    }
}
