using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 31): el ciclo de vida de la cuenta de ahorro de Fineract (solicitud, aprobación,
/// activación, rechazo y cierre) sobre la base real cifrada, con la bandeja de solicitudes y las guardias del socio.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys31Tests : E2EJourneyTest
{
    [Fact]
    public async Task Journey_SolicitudAprobacionYActivacion_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("ciclo-cuenta");
        var u = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Ciclo", "Vista", 3m, u,
            SaldoMinimoApertura: 50m, RetieneImpuesto: false, NombreCorto: "CIC1",
            Terminos: new TerminosAhorroDto(PermiteSobregiro: true, LimiteSobregiro: 200m)));
        Exitoso(producto, "CrearProductoAhorro");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo, 20000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        // El producto es el techo de lo que la cuenta puede pactar: ese ajuste no deja ni solicitud.
        await Rejected(mundo.Boot, () => Send(mundo, new SolicitarCuentaAhorro(socio, producto.Valor, u,
            new TerminosAhorroDto(LimiteSobregiro: 500m))), "no puede superar el del producto");
        Assert.Equal(0, await Db(mundo, db => db.CuentasAhorro.CountAsync()));

        var solicitada = await Send(mundo, new SolicitarCuentaAhorro(socio, producto.Valor, u,
            SaldoMinimoApertura: 20m, TasaInteresAnual: 4m));
        Exitoso(solicitada, "SolicitarCuentaAhorro");

        var bandeja = await Send(mundo, new ListarSolicitudesCuentaAhorro());
        Exitoso(bandeja, "ListarSolicitudesCuentaAhorro");
        var enBandeja = Assert.Single(bandeja.Valor);
        Assert.True(enBandeja.EstaPendienteAprobacion);
        Assert.Equal(4m, enBandeja.TasaPactada);
        Assert.Equal(20m, enBandeja.SaldoMinimoApertura);

        // Pendiente no opera, no se activa sin aprobarse y compromete al socio.
        await Rejected(mundo.Boot, () => Send(mundo, new DepositarAhorro(
            solicitada.Valor, 10m, efectivoId, u, TurnoId: turnoId)), "pendiente de aprobación");
        await Rejected(mundo.Boot, () => Send(mundo, new ActivarCuentaAhorro(solicitada.Valor, u)), "aprobada");
        await Rejected(mundo.Boot, () => Send(mundo, new CerrarCliente(socio, u, "E2E cierre")),
            "por aprobar o por activar");

        Exitoso(await Send(mundo, new AprobarCuentaAhorro(solicitada.Valor, u)), "AprobarCuentaAhorro");
        Exitoso(await Send(mundo, new DeshacerAprobacionCuentaAhorro(solicitada.Valor, u)), "DeshacerAprobacion");
        Exitoso(await Send(mundo, new AprobarCuentaAhorro(solicitada.Valor, u)), "AprobarCuentaAhorro (otra vez)");

        // Rige el mínimo que se aprobó para la cuenta (20), no el del producto (50).
        await Rejected(mundo.Boot, () => Send(mundo, new ActivarCuentaAhorro(
            solicitada.Valor, u, 10m, efectivoId, turnoId)), "depósito inicial mínimo");
        Exitoso(await Send(mundo, new ActivarCuentaAhorro(solicitada.Valor, u, 20m, efectivoId, turnoId)),
            "ActivarCuentaAhorro");

        var (estado, saldo, aprobadaPor, activadaPor, asientos) = await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.AsNoTracking().SingleAsync(x => x.Id == solicitada.Valor);
            return (c.Estado, c.Saldo, c.AprobadaPor, c.ActivadaPor,
                await db.AsientosContables.CountAsync(a => a.OrigenId == c.Id));
        });
        Assert.Equal(EstadoCuentaAhorro.Activa, estado);
        Assert.Equal(20m, saldo);
        Assert.Equal(u, aprobadaPor);
        Assert.Equal(u, activadaPor);
        Assert.Equal(1, asientos);

        // Una cuenta activa ya opera y no se vuelve a aprobar ni a activar.
        Exitoso(await Send(mundo, new DepositarAhorro(solicitada.Valor, 30m, efectivoId, u, TurnoId: turnoId)),
            "DepositarAhorro");
        await Rejected(mundo.Boot, () => Send(mundo, new AprobarCuentaAhorro(solicitada.Valor, u)), "pendiente de aprobación");
        await Rejected(mundo.Boot, () => Send(mundo, new ActivarCuentaAhorro(solicitada.Valor, u)), "aprobada");
        Assert.Empty((await Send(mundo, new ListarSolicitudesCuentaAhorro())).Valor);
    }

    [Fact]
    public async Task Journey_RechazoYDesistimiento_NoMuevenDineroYLiberanAlSocio()
    {
        var mundo = await MundoLogueadoAsync("rechazo-cuenta");
        var u = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Rechazo", "Vista", 3m, u,
            RetieneImpuesto: false, NombreCorto: "CIC2"));
        Exitoso(producto, "CrearProductoAhorro");
        var socio = await SocioActivoAsync(mundo, "1101010104");

        var primera = await Send(mundo, new SolicitarCuentaAhorro(socio, producto.Valor, u));
        var segunda = await Send(mundo, new SolicitarCuentaAhorro(socio, producto.Valor, u));
        Exitoso(primera, "primera solicitud");
        Exitoso(segunda, "segunda solicitud");

        await Rejected(mundo.Boot, () => Send(mundo, new RechazarCuentaAhorro(primera.Valor, u, "  ")), "motivo");
        Exitoso(await Send(mundo, new RechazarCuentaAhorro(primera.Valor, u, "Documentos incompletos")), "Rechazar");
        Exitoso(await Send(mundo, new RetirarSolicitudCuentaAhorro(segunda.Valor, u, "El socio desistió")), "Retirar");

        var cuentas = await Db(mundo, db => db.CuentasAhorro.AsNoTracking().ToListAsync());
        Assert.Equal(EstadoCuentaAhorro.Rechazada, cuentas.Single(c => c.Id == primera.Valor).Estado);
        Assert.Equal("Documentos incompletos", cuentas.Single(c => c.Id == primera.Valor).MotivoCierre);
        Assert.Equal(EstadoCuentaAhorro.Desistida, cuentas.Single(c => c.Id == segunda.Valor).Estado);
        Assert.All(cuentas, c => Assert.Equal(0m, c.Saldo));
        Assert.Equal(0, await Db(mundo, db => db.AsientosContables.CountAsync(a => a.OrigenId == primera.Valor)));

        // Ninguna de las dos cuenta ya: el socio se puede cerrar y las solicitudes no se reabren.
        Exitoso(await Send(mundo, new CerrarCliente(socio, u, "E2E cierre")), "CerrarCliente");
        await Rejected(mundo.Boot, () => Send(mundo, new AprobarCuentaAhorro(primera.Valor, u)), "pendiente de aprobación");
        Assert.Empty((await Send(mundo, new ListarSolicitudesCuentaAhorro())).Valor);
        Assert.Equal(primera.Valor, Assert.Single((await Send(mundo, new ListarSolicitudesCuentaAhorro("Rechazada"))).Valor).Id);
        Assert.Equal(segunda.Valor, Assert.Single((await Send(mundo, new ListarSolicitudesCuentaAhorro("Desistida"))).Valor).Id);
    }
}
