using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.E2E;

/// <summary>
/// Integración de journeys (parte 33): el ciclo de vida del producto que verá el contador, sobre la base real cifrada.
/// Un producto nace sin habilitar, no opera, se le asignan sus roles uno a uno, se habilita y recién entonces abre
/// cuentas. Y si a una instalación ya en marcha le falta un rol, el cierre nocturno se detiene diciendo qué producto y
/// qué cuenta configurar, sin dejar nada a medias, y retoma apenas se configura.
/// </summary>
public sealed class E2EJourneys33Tests : E2EJourneyTest
{
    private static readonly DateOnly Dia = new(2026, 10, 3);

    private static Task<IReadOnlyList<SICAFIN.Application.Productos.Dtos.ProductoPendienteDto>> PendientesAsync(Mundo mundo) =>
        Task.Run(async () =>
        {
            var r = await Send(mundo, new ListarProductosPendientesDeHabilitar());
            Exitoso(r, "ListarProductosPendientesDeHabilitar");
            return r.Valor;
        });

    [Fact]
    public async Task Journey_ProductoNaceSinHabilitar_NoOperaHastaTenerSusRolesYHabilitarse_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("habilitar");
        FijarFecha(mundo, Dia);
        var u = mundo.Usuario;

        // Se crea por el comando directo (sin el atajo que da roles a las jornadas): nace sin habilitar.
        var creado = await Enviar(mundo, new CrearProductoAhorro("E2E Ciclo", "Vista", 12m, u, NombreCorto: "T033"));
        Exitoso(creado, "CrearProductoAhorro");
        var producto = creado.Valor;

        var pendiente = Assert.Single(await PendientesAsync(mundo), p => p.ProductoId == producto);
        Assert.Equal("Ahorro", pendiente.Tipo);
        Assert.False(pendiente.ListoParaHabilitar);
        Assert.Contains("depósitos de socios", pendiente.RolesFaltantes);

        // No opera: ni abre cuentas ni se habilita sin sus roles. El rechazo no deja rastro.
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo);
        var efectivo = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        await Rejected(mundo.Boot,
            () => Enviar(mundo, new AbrirCuentaAhorro(socio, producto, u, 100m, efectivo, turno)),
            "no está activo");
        await Rejected(mundo.Boot,
            () => Enviar(mundo, new HabilitarProductoAhorro(producto, u)),
            "faltan las cuentas contables");

        // Roles a medias: sigue pendiente y dice cuáles faltan.
        var obligatorios = RolContableAhorroExtensiones.Requeridos(permiteSobregiro: false).ToHashSet();
        var requeridos = PlanContablePrueba.RolesAhorro.Where(r => obligatorios.Contains(r.Rol)).ToList();
        foreach (var (rol, codigo) in requeridos.Take(requeridos.Count - 1))
            Exitoso(await Enviar(mundo, new CrearMapeoRolProducto(producto, rol, codigo, null, u)), $"rol {rol}");

        var aMedias = Assert.Single(await PendientesAsync(mundo), p => p.ProductoId == producto);
        Assert.False(aMedias.ListoParaHabilitar);
        Assert.Single(aMedias.RolesFaltantes);

        // El último rol lo deja listo, y recién ahí se habilita.
        var (ultimoRol, ultimaCuenta) = requeridos[^1];
        Exitoso(await Enviar(mundo, new CrearMapeoRolProducto(producto, ultimoRol, ultimaCuenta, null, u)), "último rol");
        Assert.True(Assert.Single(await PendientesAsync(mundo), p => p.ProductoId == producto).ListoParaHabilitar);

        Exitoso(await Enviar(mundo, new HabilitarProductoAhorro(producto, u)), "HabilitarProductoAhorro");
        Assert.DoesNotContain(await PendientesAsync(mundo), p => p.ProductoId == producto);

        var cuenta = await Enviar(mundo, new AbrirCuentaAhorro(socio, producto, u, 100m, efectivo, turno));
        Exitoso(cuenta, "AbrirCuentaAhorro ya habilitado");
        var saldo = await Db(mundo, async db => (await db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuenta.Valor)).Saldo);
        Assert.Equal(100m, saldo);

        // Una persona lo retira: ya no está pendiente de nada y el listado dice que está desactivado.
        Exitoso(await Enviar(mundo, new DesactivarProductoAhorro(producto, u, "Fuera de vigencia")), "Desactivar");
        Assert.DoesNotContain(await PendientesAsync(mundo), p => p.ProductoId == producto);
        var retirado = (await Send(mundo, new ListarProductosAhorro())).Valor.Single(p => p.Id == producto);
        Assert.Equal("Desactivado", retirado.Estado);
        Assert.False(retirado.Activo);

        // Un producto que nunca se habilitó aparece pendiente; descartarlo lo saca del aviso sin habilitarlo.
        var descartable = await Enviar(mundo, new CrearProductoAhorro("E2E Por error", "Vista", 1m, u, NombreCorto: "T035"));
        Exitoso(descartable, "CrearProductoAhorro descartable");
        Assert.Single(await PendientesAsync(mundo), p => p.ProductoId == descartable.Valor);
        Exitoso(await Enviar(mundo, new DesactivarProductoAhorro(descartable.Valor, u, "Creado por error")), "Descartar");
        Assert.DoesNotContain(await PendientesAsync(mundo), p => p.ProductoId == descartable.Valor);
    }

    [Fact]
    public async Task Journey_CierreNocturno_SiFaltaUnRolSeDetieneNombrandoElProductoYRetomaAlConfigurarlo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cierre-rol");
        FijarFecha(mundo, Dia);
        var u = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Libreta Cierre", "Vista", 12m, u, NombreCorto: "T034"));
        Exitoso(producto, "CrearProductoAhorro");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo);
        var efectivo = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socio, producto.Valor, u, 1000m, efectivo, turno));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        // Instalación con el rol de intereses por pagar sin cuenta (por ejemplo, creada antes de exigir roles por producto).
        await Db(mundo, async db =>
        {
            var rol = await db.MapeosRolProducto.SingleAsync(m =>
                m.ProductoId == producto.Valor && m.Rol == RolContableAhorro.InteresCausadoPorPagar);
            db.MapeosRolProducto.Remove(rol);
            await db.SaveChangesAsync();
            return 0;
        });

        FijarFecha(mundo, Dia.AddDays(2));
        var detenido = await Rejected(mundo.Boot,
            () => Send(mundo, new ProcesarCierreDiarioSistema(u)),
            "«E2E Libreta Cierre»", "EjecucionesProceso", "ProcesosProgramados", "Notificaciones");
        var mensaje = detenido.Errores[0].Mensaje;
        Assert.Contains("intereses causados por pagar", mensaje);
        Assert.Contains("El cierre quedó detenido en este paso", mensaje);

        // La bitácora lo registra como fallo, y la cuenta no quedó con interés a medias.
        var ejecucion = await Db(mundo, db => db.EjecucionesProceso.AsNoTracking().OrderBy(e => e.Inicio).LastAsync());
        Assert.Equal(EstadoEjecucion.Fallo, ejecucion.Estado);
        Assert.Contains("E2E Libreta Cierre", ejecucion.Error);
        var sinTocar = await Db(mundo, db => db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuenta.Valor));
        Assert.Equal(0m, sinTocar.InteresCausado);
        Assert.Equal(Dia, sinTocar.FechaUltimoDevengo);

        // El contador configura la cuenta y el cierre sigue sin duplicar nada.
        Exitoso(await Enviar(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.InteresCausadoPorPagar, "2.5.01.90.10", null, u)), "rol repuesto");
        var retomado = await Send(mundo, new ProcesarCierreDiarioSistema(u));
        Exitoso(retomado, "cierre retomado");

        var devengada = await Db(mundo, db => db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuenta.Valor));
        Assert.Equal(Dia.AddDays(1), devengada.FechaUltimoDevengo);
        Assert.True(devengada.InteresCausado > 0m);
    }
}
