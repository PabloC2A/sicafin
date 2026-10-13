using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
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
/// Integración de journeys (parte 3): aportes, ciclo de vida del socio y cargos.
/// </summary>
public sealed class E2EJourneys3Tests : E2EJourneyTest
{
    [Fact]
    public async Task Journey_Aportes_CompraCertificados_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("aportes");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAporte("E2E Aporte", 10m, usuario));
        Exitoso(producto, "CrearProductoAporte");

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo, 5000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new AbrirCuentaAporte(socioId, producto.Valor, usuario));
        Exitoso(cuenta, "AbrirCuentaAporte");

        Exitoso(await Send(mundo, new ComprarCertificados(cuenta.Valor, 5, efectivoId, usuario, TurnoId: turnoId)),
            "ComprarCertificados");

        var (certificados, total) = await Db(mundo, async db =>
        {
            var c = await db.CuentasAporte.SingleAsync(x => x.Id == cuenta.Valor);
            return (c.Certificados, c.Total);
        });
        Assert.Equal(5, certificados);
        Assert.Equal(50m, total);
    }

    [Fact]
    public async Task Journey_Socio_SuspenderReactivarCerrar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("ciclo");
        var usuario = mundo.Usuario;
        var socioId = await SocioActivoAsync(mundo, "1701234567");

        Exitoso(await Send(mundo, new SuspenderCliente(socioId, usuario, "Mora")), "SuspenderCliente");
        Assert.Equal(EstadoCliente.Suspendido,
            await Db(mundo, async db => (await db.Clientes.SingleAsync(c => c.Id == socioId)).Estado));

        Exitoso(await Send(mundo, new ReactivarCliente(socioId, usuario)), "ReactivarCliente");
        Assert.Equal(EstadoCliente.Activo,
            await Db(mundo, async db => (await db.Clientes.SingleAsync(c => c.Id == socioId)).Estado));

        Exitoso(await Send(mundo, new CerrarCliente(socioId, usuario, "Retiro")), "CerrarCliente");
        Assert.Equal(EstadoCliente.Cerrado,
            await Db(mundo, async db => (await db.Clientes.SingleAsync(c => c.Id == socioId)).Estado));
    }

    [Fact]
    public async Task Journey_Cargo_AplicarYCobrar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cargo");
        var usuario = mundo.Usuario;

        var socioId = await SocioActivoAsync(mundo, "1710034065");
        var turnoId = await TurnoAbiertoAsync(mundo, 5000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var catalogo = await Send(mundo, new CrearCargo("E2E multa", 25m, "Cliente", "Manual", usuario, CuentaIngresoCodigo: "5.4.90.05.05"));
        Exitoso(catalogo, "CrearCargo");

        var aplicado = await Send(mundo, new AplicarCargo(socioId, catalogo.Valor, usuario));
        Exitoso(aplicado, "AplicarCargo");

        Exitoso(await Send(mundo, new PagarCargo(aplicado.Valor, 25m, efectivoId, usuario, TurnoId: turnoId)),
            "PagarCargo");

        var (saldo, estado) = await Db(mundo, async db =>
        {
            var c = await db.CargosCliente.SingleAsync(x => x.Id == aplicado.Valor);
            return (c.SaldoPendiente, c.Estado);
        });
        Assert.Equal(0m, saldo);
        Assert.Equal(EstadoCargoCliente.Pagado, estado);

        // El cobro entra por la fuente de fondos de la organización y se acredita al ingreso del cargo.
        var asiento = await Db(mundo, db => db.AsientosContables.SingleAsync(a => a.OrigenId == aplicado.Valor));
        Assert.Equal("CARGO_CLIENTE_PAGO", asiento.Origen);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == "1.1.01.05.05" && p.Debe == 25m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == "5.4.90.05.05" && p.Haber == 25m);
    }
}
