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
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 14): mora diaria, arqueo con diferencia y caja por comando.
/// </summary>
public sealed class E2EJourneys14Tests : E2EJourneyTest
{

    [Fact]
    public async Task Journey_Mora_CalificacionDiariaDetectaVencidos_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("mora");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Mora", sucursalId, usuario));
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
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        var solicitud = await Send(mundo, new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, usuario)), "AprobarCredito");
        Exitoso(await Send(mundo, new DesembolsarCredito(creditoId, efectivoId, usuario, turno.Valor)),
            "DesembolsarCredito");

        // Simula 60 días de atraso en las 3 primeras cuotas.
        await Db(mundo, async db =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE CuotaCredito SET Vencimiento = '2026-08-04' WHERE CreditoId = {0} AND Numero <= 3",
                creditoId);
            return 0;
        });

        // Escalera de mora para que el batch etiquete.
        var canasta = await Send(mundo, new CrearCanastaMora("E2E", "E2E Mora", 1, null, usuario));
        Exitoso(canasta, "CrearCanastaMora");
        Exitoso(await Send(mundo, new CrearRangoMora("E2EA", "De 1 a 15", 1, 15, 2m, canasta.Valor, usuario)),
            "CrearRangoMora");
        Exitoso(await Send(mundo, new CrearRangoMora("E2E60", "De 31 a 90", 31, 90, 20m, canasta.Valor, usuario)),
            "CrearRangoMora60");

        var mora = await Send(mundo, new CalificarMoraDiaria(usuario));
        Exitoso(mora, "CalificarMoraDiaria");
        Assert.True(mora.Valor >= 1);
    }

    [Fact]
    public async Task Journey_Caja_ArqueoConFaltanteReportaDiferencia_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("faltante");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var caja = await Send(mundo, new CrearCaja("E2E Faltante", sucursalId, usuario));
        Exitoso(caja, "CrearCaja");

        Guid personalId = await Db(mundo, async db =>
        {
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return personal.Id;
        });
        var turno = await Send(mundo, new AbrirTurno(caja.Valor, personalId, 1000m, usuario));
        Exitoso(turno, "AbrirTurno");

        // El conteo físico da 20 menos: faltante de 20.
        Exitoso(await Send(mundo, new CerrarTurno(turno.Valor, 980m, usuario)), "CerrarTurno");
        Assert.Equal(-20m, await Db(mundo, async db =>
            (await db.TurnosCaja.SingleAsync(t => t.Id == turno.Valor)).Diferencia));
    }

    [Fact]
    public async Task Journey_Caja_DesactivarPorComando_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("desactivar-caja");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var caja = await Send(mundo, new CrearCaja("E2E Temporal", sucursalId, usuario));
        Exitoso(caja, "CrearCaja");

        Exitoso(await Send(mundo, new DesactivarCaja(caja.Valor, usuario, "Cierre de punto")), "DesactivarCaja");
        Assert.False(await Db(mundo, async db =>
            (await db.Cajas.SingleAsync(c => c.Id == caja.Valor)).Activa));
    }
}
