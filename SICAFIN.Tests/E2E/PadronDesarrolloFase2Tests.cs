using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.E2E;

public sealed class PadronDesarrolloFase2Tests : E2EJourneyTest
{
    [Fact]
    public async Task BusquedaNombreCompletoConMayusculasYTildesRespetaFiltroYPaginacion()
    {
        var mundo = await MundoLogueadoAsync("padron-nombres");
        var ids = await Db(mundo, async db =>
        {
            var agency = await db.Sucursales.Select(s => s.Id).FirstAsync();
            var first = Cliente.Crear("CLI-01-000001", "P00001", TipoDocumento.Pasaporte, "Ángel David", "Quintero Briones", agency, new(2025, 5, 13), mundo.Usuario);
            var second = Cliente.Crear("CLI-01-000002", "P00002", TipoDocumento.Pasaporte, "Ángel David", "Quintero Briones", agency, new(2025, 6, 13), mundo.Usuario);
            first.Aprobar(mundo.Usuario);
            db.Clientes.AddRange(first, second); await db.SaveChangesAsync(); return new[] { first.Id, second.Id };
        });
        var found = await Send(mundo, new ListarClientes("ÁNGEL DAVID QUINTERO BRIONES", TamanoPagina: 1)); Exitoso(found, "Nombre completo");
        Assert.Equal(2, found.Valor.Total); Assert.Equal(2, found.Valor.TotalPaginas);
        var next = await Send(mundo, new ListarClientes("ángel david quintero briones", Pagina: 2, TamanoPagina: 1)); Exitoso(next, "Página 2");
        Assert.NotEqual(found.Valor.Items[0].Id, next.Valor.Items[0].Id);
        var active = await Send(mundo, new ListarClientes("ÁNGEL DAVID QUINTERO BRIONES", "Activo")); Exitoso(active, "Filtro de estado");
        Assert.Equal(ids[0], Assert.Single(active.Valor.Items).Id);
        var number = await Send(mundo, new ListarClientes("CLI-01-000002")); Exitoso(number, "Número de socio");
        Assert.Equal(ids[1], Assert.Single(number.Valor.Items).Id);
        foreach (var wildcard in new[] { "%", "_", "\\" })
        {
            var literal = await Send(mundo, new ListarClientes(wildcard)); Exitoso(literal, "Búsqueda literal");
            Assert.Empty(literal.Valor.Items);
        }
        Assert.Equal(2, await Db(mundo, db => db.Clientes.CountAsync()));
    }
}
