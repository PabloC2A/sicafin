using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Productos.Comandos;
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
/// Integración de journeys (parte 10): cargo al ahorro, excedentes/dividendo y oficial del socio.
/// </summary>
public sealed class E2EJourneys10Tests : E2EJourneyTest
{
    [Fact]
    public async Task Journey_Ahorro_CargoMantenimientoDescuenta_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cargo-ahorro");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista", "Vista", 2.5m, usuario, NombreCorto: "T001"));
        Exitoso(producto, "CrearProductoAhorro");

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo, 20000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socioId, producto.Valor, usuario,
            DepositoInicial: 500m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        Exitoso(await Send(mundo, new AplicarCargoAhorro(cuenta.Valor, 25m, usuario, "Mantenimiento")),
            "AplicarCargoAhorro");

        Assert.Equal(475m, await Db(mundo, async db =>
            (await db.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Valor)).Saldo));
    }

    [Fact]
    public async Task Journey_Aporte_ExcedenteYPagoDividendo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("dividendo");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAporte("E2E Aporte", 10m, usuario));
        Exitoso(producto, "CrearProductoAporte");

        var socio1 = await SocioActivoAsync(mundo, "1101010104");
        var socio2 = await SocioActivoAsync(mundo, "1701234567");
        var turnoId = await TurnoAbiertoAsync(mundo, 20000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        async Task<Guid> SocioConCuenta(Guid socio)
        {
            var cuenta = await Send(mundo, new AbrirCuentaAporte(socio, producto.Valor, usuario));
            Exitoso(cuenta, "AbrirCuentaAporte");
            Exitoso(await Send(mundo, new ComprarCertificados(cuenta.Valor, 10, efectivoId, usuario, TurnoId: turnoId)),
                "ComprarCertificados");
            return cuenta.Valor;
        }

        var cuenta1 = await SocioConCuenta(socio1);
        _ = await SocioConCuenta(socio2);

        // La asamblea distribuye 100 del ejercicio entre las cuentas.
        var distribuidas = await Send(mundo, new DistribuirExcedentes(2025, 100m, usuario));
        Exitoso(distribuidas, "DistribuirExcedentes");
        Assert.Equal(2, distribuidas.Valor);

        // La declaración asienta el patrimonio de excedentes contra el pasivo por pagar, con su origen semántico.
        var declaracion = await Db(mundo, db => db.AsientosContables.SingleAsync(a => a.Origen == "EXCEDENTE_DECLARACION"));
        Assert.Contains(declaracion.Partidas, p => p.CuentaCodigo == "3.6.01.05" && p.Debe == 100m);
        Assert.Contains(declaracion.Partidas, p => p.CuentaCodigo == "2.5.90.90.30" && p.Haber == 100m);

        // Un ejercicio no se reparte dos veces: el segundo reparto pagaría de nuevo el mismo excedente.
        var repetida = await Send(mundo, new DistribuirExcedentes(2025, 100m, usuario));
        Assert.False(repetida.EsExitoso);
        Assert.Contains("ya se distribuyeron", string.Join(" ", repetida.Errores.Select(e => e.Mensaje)));
        Assert.Equal(1, await Db(mundo, db => db.AsientosContables.CountAsync(a => a.Origen == "EXCEDENTE_DECLARACION")));

        var pagado = await Send(mundo, new PagarDividendo(cuenta1, efectivoId, usuario, TurnoId: turnoId));
        Exitoso(pagado, "PagarDividendo");
        Assert.Equal(50m, pagado.Valor);

        // El pago debita el pasivo y acredita los fondos del producto por el canal de pago.
        var pago = await Db(mundo, db => db.AsientosContables.SingleAsync(a => a.Origen == "EXCEDENTE_PAGO"));
        Assert.Contains(pago.Partidas, p => p.CuentaCodigo == "2.5.90.90.30" && p.Debe == 50m);
        Assert.Contains(pago.Partidas, p => p.CuentaCodigo == "1.1.01.05.05" && p.Haber == 50m);

        // El reparto de otro ejercicio sí se permite.
        Exitoso(await Send(mundo, new DistribuirExcedentes(2026, 10m, usuario)), "DistribuirExcedentes 2026");
    }

    [Fact]
    public async Task Journey_Socio_AsignarYQuitarOficial_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("oficial");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var oficial = await Send(mundo, new CrearPersonal("Ofi", "E2E", "1710034065", "0999999999",
            sucursalId, true, usuario, Puesto: "Oficial"));
        Exitoso(oficial, "CrearPersonal");

        var socioId = await SocioActivoAsync(mundo, "1701234567");

        Exitoso(await Send(mundo, new AsignarOficialCliente(socioId, oficial.Valor, usuario)),
            "AsignarOficial");
        Assert.Equal(oficial.Valor, await Db(mundo, async db =>
            (await db.Clientes.SingleAsync(c => c.Id == socioId)).OficialId));

        Exitoso(await Send(mundo, new AsignarOficialCliente(socioId, null, usuario)), "QuitarOficial");
        Assert.Null(await Db(mundo, async db =>
            (await db.Clientes.SingleAsync(c => c.Id == socioId)).OficialId));
    }
}
