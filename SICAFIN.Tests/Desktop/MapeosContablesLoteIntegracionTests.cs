using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

public sealed class MapeosContablesLoteIntegracionTests : E2EJourneyTest
{
    [Theory]
    [InlineData("Ahorro", "Control", "2.1.01.35.05", "MapeosRolProducto")]
    [InlineData("Credito", "CarteraDeCreditos", "1.4.02.05", "MapeosRolCredito")]
    [InlineData("Aporte", "CapitalSocial", "3.1.03.05.05", "MapeosRolAporte")]
    public async Task Lote_ValidaTodoYRevierteSiFallaLaSegundaInsercion(
        string tipo, string segundoRol, string segundaCuenta, string tabla)
    {
        var mundo = await MundoLogueadoAsync("lote-" + tipo.ToLowerInvariant());
        var creado = tipo switch
        {
            "Ahorro" => await Enviar(mundo, new CrearProductoAhorro("Ahorro lote", "Vista", 2m, mundo.Usuario, RetieneImpuesto: false, NombreCorto: "LOTE")),
            "Credito" => await Enviar(mundo, new CrearProductoCredito("Credito lote", 12m, 100m, 1000m, 12, mundo.Usuario)),
            _ => await Enviar(mundo, new CrearProductoAporte("Aporte lote", 10m, mundo.Usuario))
        };
        Exitoso(creado, "crear producto");
        var id = creado.Valor;
        CuentaRolContable[] validas = [new("ReferenciaFondos", "1.1.01.05.05"), new(segundoRol, segundaCuenta)];
        async Task<int> Contar() => await Db(mundo, async db => tipo switch
        {
            "Ahorro" => await db.MapeosRolProducto.CountAsync(m => m.ProductoId == id),
            "Credito" => await db.MapeosRolCredito.CountAsync(m => m.ProductoCreditoId == id),
            _ => await db.MapeosRolAporte.CountAsync(m => m.ProductoAporteId == id)
        });
        var invalido = await Enviar(mundo, new GuardarMapeosContablesProducto(id, tipo,
            [validas[0], new(segundoRol, "99.99")], mundo.Usuario));
        Assert.False(invalido.EsExitoso);
        Assert.Equal(0, await Contar());

        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var total = tipo switch
            {
                "Ahorro" => await db.MapeosRolProducto.CountAsync(),
                "Credito" => await db.MapeosRolCredito.CountAsync(),
                _ => await db.MapeosRolAporte.CountAsync()
            };
            // Tabla y umbral provienen exclusivamente de los datos fijos de esta prueba.
#pragma warning disable EF1002
            await db.Database.ExecuteSqlRawAsync($"CREATE TRIGGER FallarSegundoMapeo BEFORE INSERT ON {tabla} WHEN (SELECT COUNT(*) FROM {tabla}) >= {total + 1} BEGIN SELECT RAISE(ABORT, 'fallo de prueba'); END;");
#pragma warning restore EF1002
        }
        await Assert.ThrowsAnyAsync<Exception>(() => Enviar(mundo, new GuardarMapeosContablesProducto(id, tipo, validas, mundo.Usuario)));
        Assert.Equal(0, await Contar());
        using (var scope = mundo.Boot.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<SicafinDbContext>().Database.ExecuteSqlRawAsync("DROP TRIGGER FallarSegundoMapeo");
        Exitoso(await Enviar(mundo, new GuardarMapeosContablesProducto(id, tipo, validas, mundo.Usuario)), "guardar lote");
        Assert.Equal(2, await Contar());

        async Task<string> CuentaReferencia() => await Db(mundo, async db => tipo switch
        {
            "Ahorro" => await db.MapeosRolProducto.Where(m => m.ProductoId == id && m.Rol == SICAFIN.Domain.Contabilidad.RolContableAhorro.ReferenciaFondos).Select(m => m.CuentaCodigo).SingleAsync(),
            "Credito" => await db.MapeosRolCredito.Where(m => m.ProductoCreditoId == id && m.Rol == SICAFIN.Domain.Contabilidad.RolContableCredito.ReferenciaFondos).Select(m => m.CuentaCodigo).SingleAsync(),
            _ => await db.MapeosRolAporte.Where(m => m.ProductoAporteId == id && m.Rol == SICAFIN.Domain.Contabilidad.RolContableAporte.ReferenciaFondos).Select(m => m.CuentaCodigo).SingleAsync()
        });
        CuentaRolContable cambio = new("ReferenciaFondos", "1.4.04.05");
        var edicionInvalida = await Enviar(mundo, new GuardarMapeosContablesProducto(id, tipo,
            [cambio, new(segundoRol, "99.99")], mundo.Usuario));
        Assert.False(edicionInvalida.EsExitoso);
        Assert.Equal("1.1.01.05.05", await CuentaReferencia());
        Exitoso(await Enviar(mundo, new GuardarMapeosContablesProducto(id, tipo,
            [cambio, validas[1]], mundo.Usuario)), "actualizar lote");
        Assert.Equal("1.4.04.05", await CuentaReferencia());
        Assert.Equal(2, await Contar());
    }
}
