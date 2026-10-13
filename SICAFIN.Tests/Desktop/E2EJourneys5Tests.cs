using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 5): exoneración/anulación de cargos, DPF y reasignación de cartera.
/// </summary>
public sealed class E2EJourneys5Tests : E2EJourneyTest
{
    [Fact]
    public async Task Journey_Cargo_ExonerarPagarYAnular_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("exonerar");
        var usuario = mundo.Usuario;

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo, 5000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var catalogo = await Send(mundo, new CrearCargo("E2E cargo", 25m, "Cliente", "Manual", usuario, CuentaIngresoCodigo: "5.4.90.05.05"));
        Exitoso(catalogo, "CrearCargo");
        var aplicado = await Send(mundo, new AplicarCargo(socioId, catalogo.Valor, usuario));
        Exitoso(aplicado, "AplicarCargo");

        // Exoneración parcial: 10 perdonados, 15 por cobrar.
        Exitoso(await Send(mundo, new ExonerarCargo(aplicado.Valor, 10m, "Apoyo social", efectivoId, usuario)),
            "ExonerarCargo");
        Assert.Equal(15m, await Db(mundo, async db =>
            (await db.CargosCliente.SingleAsync(x => x.Id == aplicado.Valor)).SaldoPendiente));

        Exitoso(await Send(mundo, new PagarCargo(aplicado.Valor, 15m, efectivoId, usuario, TurnoId: turnoId)),
            "PagarCargo");
        Assert.Equal(EstadoCargoCliente.Pagado, await Db(mundo, async db =>
            (await db.CargosCliente.SingleAsync(x => x.Id == aplicado.Valor)).Estado));

        // Cargo intacto se puede anular.
        var otro = await Send(mundo, new AplicarCargo(socioId, catalogo.Valor, usuario));
        Exitoso(otro, "AplicarCargo2");
        Exitoso(await Send(mundo, new AnularCargo(otro.Valor, "Duplicado", usuario)), "AnularCargo");
        Assert.Equal(EstadoCargoCliente.Anulado, await Db(mundo, async db =>
            (await db.CargosCliente.SingleAsync(x => x.Id == otro.Valor)).Estado));
    }

    [Fact]
    public async Task Journey_DPF_ConstitucionConVencimiento_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("dpf");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E PF", "PlazoFijo", 6m, usuario, PlazoMeses: 3, NombreCorto: "T001"));
        Exitoso(producto, "CrearProductoAhorro");

        var socioId = await SocioActivoAsync(mundo, "1701234567");
        var turnoId = await TurnoAbiertoAsync(mundo, 5000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new ConstituirDpf(socioId, producto.Valor, 1000m, 90,
            efectivoId, turnoId, usuario));
        Exitoso(cuenta, "ConstituirDpf");

        var (esPf, vencimiento, saldo) = await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.SingleAsync(x => x.Id == cuenta.Valor);
            return (c.EsPlazoFijo, c.FechaVencimiento, c.Saldo);
        });
        Assert.True(esPf);
        Assert.Equal(new DateOnly(2026, 10, 3).AddDays(90), vencimiento);
        Assert.Equal(1000m, saldo);
    }

    [Fact]
    public async Task Journey_Credito_ReasignarOficial_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("reasignar");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var of1 = await Send(mundo, new CrearPersonal("Ofi", "Uno", "1710034065", "0999999999",
            sucursalId, true, usuario, Puesto: "Oficial"));
        Exitoso(of1, "CrearPersonal1");
        var of2 = await Send(mundo, new CrearPersonal("Ofi", "Dos", "1701234567", "0998888888",
            sucursalId, true, usuario, Puesto: "Oficial"));
        Exitoso(of2, "CrearPersonal2");

        Guid productoId, cajaId, efectivoId;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            var caja = Caja.Crear("E2E", sucursalId);
            db.ProductosCredito.Add(prod);
            SICAFIN.Tests.Soporte.PlanContablePrueba.HabilitarCredito(db, prod);
            db.Cajas.Add(caja);
            await db.SaveChangesAsync();
            productoId = prod.Id; cajaId = caja.Id;
            efectivoId = db.MediosPago.First(m => m.EsEfectivo).Id;
        }

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var solicitud = await Send(mundo, new SolicitarCredito(socioId, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, usuario)), "AprobarCredito");

        // Activo para que entre en la cartera reasignable.
        (Guid cajaR, Guid personalR) = await Db(mundo, async db =>
        {
            var caja = Caja.Crear("E2E reasigna", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1712345675", "0991111111", sucursalId, false);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return (caja.Id, personal.Id);
        });
        var turnoR = await Send(mundo, new AbrirTurno(cajaR, personalR, 5000m, usuario));
        Exitoso(turnoR, "AbrirTurno");
        Exitoso(await Send(mundo, new DesembolsarCredito(creditoId, efectivoId, usuario, turnoR.Valor)),
            "DesembolsarCredito");

        Exitoso(await Send(mundo, new ReasignarOficial(creditoId, of1.Valor, "Asignación", usuario)),
            "ReasignarOficial");
        Assert.Equal(of1.Valor, await Db(mundo, async db =>
            (await db.Creditos.SingleAsync(c => c.Id == creditoId)).OficialId));

        // La cartera completa del oficial 1 pasa al 2 (1 crédito).
        var cartera = await Send(mundo, new ReasignarCartera(of1.Valor, of2.Valor, "Rotación", usuario));
        Exitoso(cartera, "ReasignarCartera");
        Assert.Equal(1, cartera.Valor);
        Assert.Equal(of2.Valor, await Db(mundo, async db =>
            (await db.Creditos.SingleAsync(c => c.Id == creditoId)).OficialId));
    }
}
