using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Auditoria;
namespace SICAFIN.Tests.Persistencia;
/// <summary>Historial de actividad de un socio leído de la auditoría de comandos, sobre SQLite real.</summary>
public sealed class AuditoriaRepositorioTests
{
    [Fact]
    public async Task Sqlite_HistorialFiltraSocioYFechaYPaginaSinExponerTrama()
    {
        using var cn=new SqliteConnection("DataSource=:memory:");await cn.OpenAsync();
        using var db=new SicafinDbContext(new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(cn).Options);await db.Database.EnsureCreatedAsync();
        var suc=Sucursal.Crear("Matriz","01");db.Sucursales.Add(suc);
        var socio=Cliente.Crear("CLI-01-000001","1101010104",TipoDocumento.Cedula,"Juan","Pérez",suc.Id,new DateOnly(2026,10,5),"operador");db.Clientes.Add(socio);
        for(int i=0;i<23;i++)db.Set<AuditoriaComando>().Add(AuditoriaComando.Registrar("operador","ActualizarCliente","Clientes",new DateOnly(2026,10,5),true,trama:"{\"ClienteId\":\""+socio.Id+"\"}"));
        db.Set<AuditoriaComando>().Add(AuditoriaComando.Registrar("operador","ActualizarCliente","Clientes",new DateOnly(2026,10,5),true,trama:"{\"ClienteId\":\""+Guid.NewGuid()+"\"}"));
        await db.SaveChangesAsync();var repo=new AuditoriaRepositorio(db);
        var pagina=await repo.ListarSocioAsync(socio.Id,null,null,1);
        Assert.Equal(24,pagina.Total);Assert.Equal(10,pagina.Items.Count);
        var ultima=await repo.ListarSocioAsync(socio.Id,null,null,3);Assert.Equal(4,ultima.Items.Count);
        var ocho = await repo.ListarSocioAsync(socio.Id,null,null,1,tamanoPagina:8);
        Assert.Equal(8,ocho.Items.Count);
        var todos = await repo.ListarSocioAsync(socio.Id,null,null,1,tamanoPagina:null);
        Assert.Equal(24,todos.Items.Count);
        var vacia=await repo.ListarSocioAsync(socio.Id,DateTime.UtcNow.AddDays(1),DateTime.UtcNow.AddDays(2),1);Assert.Equal(0,vacia.Total);
        Assert.DoesNotContain(pagina.Items,x=>x.Detalle.Contains("ClienteId",StringComparison.Ordinal));
    }
}
