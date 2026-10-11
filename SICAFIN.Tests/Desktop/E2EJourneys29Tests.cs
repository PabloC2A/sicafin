using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 29): cerrar o retirar a un socio con las salvaguardas de <c>closeClient</c> de
/// Fineract sobre la base real cifrada.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys29Tests : E2EJourneyTest
{
    [Fact]
    public async Task Journey_CierreDelSocio_ExigeProductosCerrados_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cierre-socio");
        var u = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Socio", "Vista", 12m, u, NombreCorto: "T001"));
        Exitoso(producto, "CrearProductoAhorro");
        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo, 20000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socioId, producto.Valor, u,
            DepositoInicial: 100m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        // Con la cuenta abierta ni cerrar ni retirar al socio: el estado del socio no cambia.
        await Rejected(mundo.Boot, () => Send(mundo, new CerrarCliente(socioId, u, "E2E cierre")),
            "cuentas de ahorro abiertas");
        await Rejected(mundo.Boot, () => Send(mundo, new RetirarCliente(socioId, u, "E2E retiro")),
            "cuentas de ahorro abiertas");
        Assert.Equal(EstadoCliente.Activo,
            await Db(mundo, async db => (await db.Clientes.SingleAsync(c => c.Id == socioId)).Estado));

        // Con la cuenta saldada y cerrada el socio ya se puede cerrar.
        Exitoso(await Send(mundo, new RetirarAhorro(cuenta.Valor, 100m, efectivoId, u, TurnoId: turnoId)), "RetirarAhorro");
        Exitoso(await Send(mundo, new CerrarCuentaAhorro(cuenta.Valor, u)), "CerrarCuentaAhorro");
        Exitoso(await Send(mundo, new CerrarCliente(socioId, u, "E2E cierre")), "CerrarCliente");
        Assert.Equal(EstadoCliente.Cerrado,
            await Db(mundo, async db => (await db.Clientes.SingleAsync(c => c.Id == socioId)).Estado));
    }
}
