using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

public sealed class ProductoAhorroEdicionIntegracionTests : E2EJourneyTest
{
    [Fact]
    public async Task EditarDatosYRetencion_SiGrupoNoEsUsableNoGuardaParcialmente()
    {
        var mundo = await MundoLogueadoAsync("edicion-ahorro-atomica");
        var creado = await Enviar(mundo, new CrearProductoAhorro("Ahorro prueba", "Vista", 2m,
            mundo.Usuario, Descripcion: "Descripción anterior", RetieneImpuesto: false, NombreCorto: "PRUE"));
        Exitoso(creado, "crear producto");
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var filas = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE GruposImpuestos SET Activo = 0 WHERE Nombre = {GrupoImpuesto.NombreRetencionRenta}");
            Assert.Equal(1, filas);
        }
        var fallido = await Enviar(mundo, new ActualizarProductoAhorro(creado.Valor, mundo.Usuario,
            Nombre: "Nombre nuevo", TasaInteresAnual: 4m, RetieneImpuesto: true, EliminarDescripcion: true));
        Assert.False(fallido.EsExitoso);
        var antes = await Db(mundo, async db => await db.ProductosAhorro.AsNoTracking()
            .SingleAsync(p => p.Id == creado.Valor));
        Assert.Equal("Ahorro prueba", antes.Nombre);
        Assert.Equal(2m, antes.TasaInteresAnual);
        Assert.False(antes.RetieneImpuesto);
        Assert.Equal("Descripción anterior", antes.Descripcion);
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE GruposImpuestos SET Activo = 1 WHERE Nombre = {GrupoImpuesto.NombreRetencionRenta}");
        }
        var exitoso = await Enviar(mundo, new ActualizarProductoAhorro(creado.Valor, mundo.Usuario,
            Nombre: "Nombre nuevo", TasaInteresAnual: 4m, RetieneImpuesto: true, EliminarDescripcion: true));
        Exitoso(exitoso, "actualizar datos y retención");
        var despues = await Db(mundo, async db => await db.ProductosAhorro.AsNoTracking()
            .SingleAsync(p => p.Id == creado.Valor));
        Assert.Equal("Nombre nuevo", despues.Nombre);
        Assert.Equal(4m, despues.TasaInteresAnual);
        Assert.True(despues.RetieneImpuesto);
        Assert.Null(despues.Descripcion);
        Assert.NotNull(despues.GrupoImpuestoId);
    }
}
