using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 18): notificaciones, auditoría y feriados.
/// </summary>
public sealed class E2EJourneys18Tests : E2EJourneyTest
{

    [Fact]
    public async Task Journey_Reestructura_AvisaParaAprobar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("aviso");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Aviso", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Guid productoId, cajaId, personalId, efectivoId;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            var caja = Caja.Crear("E2E", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.ProductosCredito.Add(prod);
            SICAFIN.Tests.Soporte.PlanContablePrueba.HabilitarCredito(db, prod);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            productoId = prod.Id; cajaId = caja.Id; personalId = personal.Id;
            efectivoId = db.MediosPago.First(m => m.EsEfectivo).Id;
        }
        var solicitud = await Send(mundo, new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, usuario)), "AprobarCredito");
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        Exitoso(await Send(mundo, new DesembolsarCredito(creditoId, efectivoId, usuario, turno.Valor)),
            "DesembolsarCredito");

        var reest = await Send(mundo, new SolicitarReestructura(creditoId, TipoReestructura.ExtensionPlazo,
            6, 0, null, "Alivio", usuario));
        Exitoso(reest, "SolicitarReestructura");

        var avisos = await Db(mundo, db => db.Notificaciones
            .Where(n => n.Tipo == TipoNotificacion.CreditoPorAprobar && n.ReferenciaId == reest.Valor)
            .ToListAsync());
        Assert.NotEmpty(avisos);
        Assert.All(avisos, a => Assert.False(a.Leida));
    }

    [Fact]
    public async Task Journey_Auditoria_RegistraComandos_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("auditoria");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1701234567", "Cedula", "E2E", "Audit", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");

        var entradas = await Db(mundo, db => db.AuditoriaComandos
            .Where(a => a.UsuarioId == usuario && a.Exitoso)
            .ToListAsync());
        Assert.NotEmpty(entradas);
        Assert.Contains(entradas, a => a.Accion.Contains("RegistrarCliente"));
    }

    [Fact]
    public async Task Journey_Calendario_CrearFeriado_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("feriado");
        var usuario = mundo.Usuario;

        var feriado = await Send(mundo, new CrearFeriado("E2E Fin de año",
            new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 25), usuario));
        Exitoso(feriado, "CrearFeriado");

        var (nombre, desde) = await Db(mundo, async db =>
        {
            var f = await db.Feriados.SingleAsync(x => x.Id == feriado.Valor);
            return (f.Nombre, f.Desde);
        });
        Assert.Equal("E2E Fin de año", nombre);
        Assert.Equal(new DateOnly(2026, 12, 25), desde);
    }
}
