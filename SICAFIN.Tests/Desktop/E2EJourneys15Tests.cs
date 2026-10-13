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
/// Integración de journeys (parte 15): edición de cliente, subordinación y provisión.
/// </summary>
public sealed class E2EJourneys15Tests : E2EJourneyTest
{

    [Fact]
    public async Task Journey_Socio_EditarDatosYCiudad_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("editar-socio");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "Juan", "Perez",
            sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Exitoso(await Send(mundo, new ActualizarCliente(socio.Valor, usuario, "Juan Carlos", "Perez Lopez",
            Calle: "Av. 6 de Diciembre", Ciudad: "Cuenca", Provincia: "Azuay", Telefono: "072800000")), "ActualizarCliente");

        var (nombres, ciudad) = await Db(mundo, async db =>
        {
            var c = await db.Clientes
                .Include(x => x.Direcciones)
                .SingleAsync(x => x.Id == socio.Valor);
            var domicilio = c.Direcciones.FirstOrDefault(d =>
                d.EsActiva && d.Tipo == SICAFIN.Domain.Clientes.TipoDireccion.Domicilio);
            return (c.NombreCompleto, domicilio?.Ciudad);
        });
        Assert.Equal("Juan Carlos Perez Lopez", nombres);
        Assert.Equal("Cuenca", ciudad);
    }

    [Fact]
    public async Task Journey_Organizacion_SubordinarSucursal_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("subordinar");
        var usuario = mundo.Usuario;

        var matriz = await Send(mundo, new CrearSucursal("E2E Matriz", "05", usuario));
        Exitoso(matriz, "CrearSucursalMatriz");
        var agencia = await Send(mundo, new CrearSucursal("E2E Agencia", "06", usuario));
        Exitoso(agencia, "CrearSucursalAgencia");

        Exitoso(await Send(mundo, new SubordinarSucursal(agencia.Valor, matriz.Valor, usuario)),
            "SubordinarSucursal");
        Assert.Equal(matriz.Valor, await Db(mundo, async db =>
            (await db.Sucursales.SingleAsync(s => s.Id == agencia.Valor)).PadreId));

        // Liberar la agencia (volver a raíz).
        Exitoso(await Send(mundo, new SubordinarSucursal(agencia.Valor, null, usuario)), "LiberarSucursal");
        Assert.Null(await Db(mundo, async db =>
            (await db.Sucursales.SingleAsync(s => s.Id == agencia.Valor)).PadreId));
    }

    [Fact]
    public async Task Journey_Provision_GeneraSobreCarteraEnMora_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("provision");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Prov", sucursalId, usuario));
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

        await Db(mundo, async db =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE CuotaCredito SET Vencimiento = '2026-08-04' WHERE CreditoId = {0} AND Numero <= 3",
                creditoId);
            return 0;
        });

        var canasta = await Send(mundo, new CrearCanastaMora("E2E", "E2E Mora", 1, null, usuario));
        Exitoso(canasta, "CrearCanastaMora");
        Exitoso(await Send(mundo, new CrearRangoMora("E2EP", "De 31 a 90", 31, 90, 20m, canasta.Valor, usuario)),
            "CrearRangoMora");

        // Etiqueta de mora primero: la provisión usa el peldaño vigente.
        var mora = await Send(mundo, new CalificarMoraDiaria(usuario));
        Exitoso(mora, "CalificarMoraDiaria");

        // El seed trae provisiones en 0: se fija la del peldaño vigente (B1).
        Guid rangoB1 = await Db(mundo, async db =>
            (await db.RangosMora.SingleAsync(r => r.Codigo == "B1")).Id);
        Exitoso(await Send(mundo, new ActualizarProvisionRango(rangoB1, 5m, usuario)),
            "ActualizarProvisionRango");

        var provision = await Send(mundo, new GenerarProvisionDiaria(usuario));
        Exitoso(provision, "GenerarProvisionDiaria");
        Assert.Equal(1, provision.Valor);
        var guardada = await Db(mundo, db => db.ProvisionesCartera.SingleAsync(p => p.CreditoId == creditoId));
        Assert.Equal("B1", guardada.RangoCodigo);
        Assert.Equal(60m, guardada.Monto);
        Assert.Equal(60m, guardada.Ajuste);

        // Correrla otra vez el mismo día no duplica nada: el ajuste sale de lo ya provisionado.
        var segunda = await Send(mundo, new GenerarProvisionDiaria(usuario));
        Exitoso(segunda, "GenerarProvisionDiaria (repetida)");
        Assert.Equal(0, segunda.Valor);
        Assert.Equal(1, await Db(mundo, db => db.ProvisionesCartera.CountAsync(p => p.CreditoId == creditoId)));
    }

    [Fact]
    public async Task Journey_Provision_ProductoSinCuentaDeProvision_RechazaElLoteYNoDejaNada()
    {
        var mundo = await MundoLogueadoAsync("provision-sin-rol");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Prov", sucursalId, usuario));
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

        // El desembolso asienta con el origen semántico del flujo, no con un código de operación.
        Assert.Equal("CREDITO_DESEMBOLSO", await Db(mundo, async db =>
            (await db.AsientosContables.SingleAsync(a => a.OrigenId == creditoId)).Origen));

        await Db(mundo, async db =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE CuotaCredito SET Vencimiento = '2026-08-04' WHERE CreditoId = {0} AND Numero <= 3",
                creditoId);
            return 0;
        });
        var canasta = await Send(mundo, new CrearCanastaMora("E2E", "E2E Mora", 1, null, usuario));
        Exitoso(canasta, "CrearCanastaMora");
        Exitoso(await Send(mundo, new CrearRangoMora("E2EP", "De 31 a 90", 31, 90, 20m, canasta.Valor, usuario)),
            "CrearRangoMora");
        Exitoso(await Send(mundo, new CalificarMoraDiaria(usuario)), "CalificarMoraDiaria");
        Guid rangoB1 = await Db(mundo, async db => (await db.RangosMora.SingleAsync(r => r.Codigo == "B1")).Id);
        Exitoso(await Send(mundo, new ActualizarProvisionRango(rangoB1, 5m, usuario)), "ActualizarProvisionRango");

        // El contador retira la cuenta de la provisión acumulada del producto.
        await Db(mundo, async db =>
        {
            var rol = await db.MapeosRolCredito.SingleAsync(m =>
                m.ProductoCreditoId == productoId && m.Rol == SICAFIN.Domain.Contabilidad.RolContableCredito.ProvisionAcumulada);
            db.MapeosRolCredito.Remove(rol);
            await db.SaveChangesAsync();
            return 0;
        });

        var rechazada = await Send(mundo, new GenerarProvisionDiaria(usuario));

        Assert.False(rechazada.EsExitoso);
        Assert.Contains("provisión acumulada de cartera", string.Join(" ", rechazada.Errores.Select(e => e.Mensaje)));
        Assert.Equal(0, await Db(mundo, db => db.ProvisionesCartera.CountAsync(p => p.CreditoId == creditoId)));
        Assert.Equal(0m, await Db(mundo, async db => (await db.Creditos.SingleAsync(c => c.Id == creditoId)).ProvisionAcumulada));
    }
}
