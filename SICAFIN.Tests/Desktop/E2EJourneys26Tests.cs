using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 26): fase 2 del plan Fineract (impuestos) sobre la base real cifrada. La retención de
/// impuesto sobre el interés es de cada producto y de cada cuenta (withHoldTax + taxGroup), ya no un grupo global:
/// invariante de Fineract, saldo = depósitos + interés − retención, y una cuenta se puede exonerar sola.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys26Tests : E2EJourneyTest
{
    private sealed class FechaPrueba : IFechaOperativa
    {
        public DateOnly Hoy => new(2026, 10, 3);
        public DateTime Ahora => new(2026, 10, 3, 12, 0, 0);
    }

    /// <summary>Un mes después: el primer movimiento del día debe abrir el período de noviembre.</summary>
    private sealed class FechaMesSiguiente : IFechaOperativa
    {
        public DateOnly Hoy => new(2026, 11, 3);
        public DateTime Ahora => new(2026, 11, 3, 12, 0, 0);
    }

    private const string ClaveAdmin = "E2E-admin-local-2026";

    private sealed class Mundo(BootstrapResult boot)
    {
        public BootstrapResult Boot { get; } = boot;
        public SesionDto Sesion { get; set; } = null!;
        public string Usuario => Sesion.Codigo;
    }

    private BootstrapResult Arrancar<TFecha>(string nombre) where TFecha : class, IFechaOperativa
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e26-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E26-{nombre}-local",
            claveAdminOverride: ClaveAdmin,
            rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa, TFecha>()), dir);
    }

    private Task<Mundo> MundoLogueadoAsync(string nombre) => MundoLogueadoAsync<FechaPrueba>(nombre);

    private async Task<Mundo> MundoLogueadoAsync<TFecha>(string nombre) where TFecha : class, IFechaOperativa
    {
        var mundo = new Mundo(Arrancar<TFecha>(nombre));
        using (var login = mundo.Boot.Services.CreateScope())
        {
            var mediador = login.ServiceProvider.GetRequiredService<IMediator>();
            var sesion = login.ServiceProvider.GetRequiredService<SesionActual>();
            var vm = new LoginViewModel(mediador, sesion) { CodigoCajero = "admin", Password = ClaveAdmin };
            SesionDto? dto = null;
            vm.LoginSucceeded += d => dto = d;
            await vm.LoginCommand.ExecuteAsync(null);
            Assert.NotNull(dto);
            mundo.Sesion = dto!;
        }
        return mundo;
    }

    private static async Task<Resultado<T>> Send<T>(Mundo mundo, IRequest<Resultado<T>> mensaje)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(mundo.Sesion);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(mensaje);
    }

    private static async Task<T> Db<T>(Mundo mundo, Func<SicafinDbContext, Task<T>> leer)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        return await leer(scope.ServiceProvider.GetRequiredService<SicafinDbContext>());
    }

    private static void Exitoso<T>(Resultado<T> r, string paso) =>
        Assert.True(r.EsExitoso, $"{paso}: " + string.Join(" | ", r.Errores.Select(e => e.Mensaje)));

    private static async Task<Guid> SocioActivoAsync(Mundo mundo, string cedula)
    {
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(cedula, "Cedula", "E2E", "Retencion", sucursalId, mundo.Usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, mundo.Usuario)), "AprobarCliente");
        return socio.Valor;
    }

    private static async Task<Guid> TurnoAbiertoAsync(Mundo mundo)
    {
        (Guid cajaId, Guid personalId) = await Db(mundo, async db =>
        {
            var suc = db.Sucursales.First().Id;
            var caja = Caja.Crear("E2E", suc);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", suc, false);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return (caja.Id, personal.Id);
        });
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 50000m, mundo.Usuario));
        Exitoso(turno, "AbrirTurno");
        return turno.Valor;
    }

    private static Task<Guid> EfectivoAsync(Mundo mundo) =>
        Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

    /// <summary>Crea un grupo de impuesto con una sola tarifa vigente desde 2024.</summary>
    private static async Task<Guid> GrupoConTarifaAsync(Mundo mundo, string nombre, decimal porcentaje)
    {
        var grupo = await Send(mundo, new CrearGrupoImpuesto(nombre, "E2E", mundo.Usuario));
        Exitoso(grupo, $"CrearGrupoImpuesto {nombre}");
        Exitoso(await Send(mundo, new AgregarTramoImpuesto(grupo.Valor, $"{nombre} {porcentaje}%", porcentaje,
            new DateOnly(2024, 1, 1), null, "4.1.01.15.05", "2.5.05.10", mundo.Usuario)), $"AgregarTramoImpuesto {nombre}");
        return grupo.Valor;
    }

    private static async Task<Guid> GrupoPorNombreAsync(Mundo mundo, string nombre)
    {
        var grupos = await Send(mundo, new ListarGruposImpuestos());
        Exitoso(grupos, "ListarGruposImpuestos");
        return grupos.Valor.Single(g => g.Nombre == nombre).Id;
    }

    private static async Task<Guid> ProductoAsync(Mundo mundo, string nombre, bool retiene = true, Guid? grupo = null)
    {
        var producto = await Send(mundo, new CrearProductoAhorro(nombre, "Vista", 12m, mundo.Usuario,
            RetieneImpuesto: retiene, GrupoImpuestoId: grupo));
        Exitoso(producto, $"CrearProductoAhorro {nombre}");
        return producto.Valor;
    }

    private static async Task<Guid> CuentaAsync(Mundo mundo, Guid socioId, Guid productoId, Guid efectivoId, Guid turnoId)
    {
        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socioId, productoId, mundo.Usuario,
            DepositoInicial: 1200m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuenta, "AbrirCuentaAhorro");
        return cuenta.Valor;
    }

    /// <summary>Simula un mes de antigüedad para que el corte mensual procese la cuenta.</summary>
    private static async Task AntiguarAsync(Mundo mundo, params Guid[] cuentas) =>
        await Db(mundo, async db =>
        {
            foreach (var id in cuentas)
            {
                var c = await db.CuentasAhorro.SingleAsync(x => x.Id == id);
                db.Entry(c).Property(x => x.FechaApertura).CurrentValue = new DateOnly(2026, 9, 3);
                db.Entry(c).Property(x => x.FechaUltimoInteres).CurrentValue = new DateOnly(2026, 9, 3);
            }
            await db.SaveChangesAsync();
            return 0;
        });

    private static Task<CuentaAhorro> LeerAsync(Mundo mundo, Guid id) =>
        Db(mundo, db => db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == id));

    private static decimal Suma(CuentaAhorro cuenta, TipoMovimientoAhorro tipo) =>
        cuenta.Movimientos.Where(m => m.Tipo == tipo).Sum(m => m.Monto);

    private static void AssertSaldoEsDepositosMasInteresMenosRetencion(CuentaAhorro cuenta) =>
        Assert.Equal(
            Suma(cuenta, TipoMovimientoAhorro.Deposito) + Suma(cuenta, TipoMovimientoAhorro.Interes)
            - Suma(cuenta, TipoMovimientoAhorro.Retencion),
            cuenta.Saldo);

    [Fact]
    public async Task Journey_Retencion_CadaCuentaRetieneSegunSuProductoYSuConfiguracion_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("por-cuenta");
        var usuario = mundo.Usuario;

        var renta = await GrupoPorNombreAsync(mundo, GrupoImpuesto.NombreRetencionRenta);
        var diez = await GrupoConTarifaAsync(mundo, "RETENCION_10", 10m);

        // Un producto sin indicar nada sigue reteniendo con el grupo de la renta; otro retiene con su propio grupo;
        // otro no retiene.
        var pDefecto = await Send(mundo, new CrearProductoAhorro("E2E Ret Defecto", "Vista", 12m, usuario));
        Exitoso(pDefecto, "producto por omisión");
        var pDiez = await ProductoAsync(mundo, "E2E Ret Diez", grupo: diez);
        var pSin = await ProductoAsync(mundo, "E2E Sin Retención", retiene: false);

        var productos = (await Send(mundo, new ListarProductosAhorro())).Valor;
        var porDefecto = productos.Single(p => p.Id == pDefecto.Valor);
        Assert.True(porDefecto.RetieneImpuesto);
        Assert.Equal(renta, porDefecto.GrupoImpuestoId);
        Assert.Equal(diez, productos.Single(p => p.Id == pDiez).GrupoImpuestoId);
        var sinRetencion = productos.Single(p => p.Id == pSin);
        Assert.False(sinRetencion.RetieneImpuesto);
        Assert.Null(sinRetencion.GrupoImpuestoId);

        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo);
        var efectivo = await EfectivoAsync(mundo);

        var a1 = await CuentaAsync(mundo, socio, pDefecto.Valor, efectivo, turno);
        var a2 = await CuentaAsync(mundo, socio, pDiez, efectivo, turno);
        var a3 = await CuentaAsync(mundo, socio, pSin, efectivo, turno);
        var a4 = await CuentaAsync(mundo, socio, pDefecto.Valor, efectivo, turno);
        await AntiguarAsync(mundo, a1, a2, a3, a4);

        // Cada cuenta copió la retención de su producto al abrirse.
        var c1 = await LeerAsync(mundo, a1);
        Assert.True(c1.RetieneImpuesto);
        Assert.Equal(renta, c1.GrupoImpuestoId);
        Assert.Equal(diez, (await LeerAsync(mundo, a2)).GrupoImpuestoId);
        var c3 = await LeerAsync(mundo, a3);
        Assert.False(c3.RetieneImpuesto);
        Assert.Null(c3.GrupoImpuestoId);

        // Fineract (DISABLE_AT_ACCOUNT_LEVEL): una cuenta se exonera sola aunque su producto retenga.
        Exitoso(await Send(mundo, new ActualizarRetencionCuentaAhorro(a4, false, usuario)), "exonerar la cuenta 4");
        var c4 = await LeerAsync(mundo, a4);
        Assert.False(c4.RetieneImpuesto);
        Assert.Equal(renta, c4.GrupoImpuestoId); // conserva el grupo: se puede volver a encender
        Assert.Equal(usuario, c4.ModificadoPor);

        // Una cuenta de un producto que no retiene no tiene grupo y no puede retener.
        await Rejected(mundo.Boot, () => Send(mundo, new ActualizarRetencionCuentaAhorro(a3, true, usuario)), "no retiene");

        var corrida = await Send(mundo, new EjecutarInteresMensual(30, usuario));
        Exitoso(corrida, "EjecutarInteresMensual");
        Assert.Equal(4, corrida.Valor);

        // 1200 al 12 % por 30 días = 11,84 de interés. Retención: 2 % → 0,24; 10 % → 1,18; ninguna; ninguna.
        var cuentas = new List<CuentaAhorro>();
        foreach (var id in new[] { a1, a2, a3, a4 })
            cuentas.Add(await LeerAsync(mundo, id));
        Assert.Equal(1211.60m, cuentas[0].Saldo);
        Assert.Equal(1210.66m, cuentas[1].Saldo);
        Assert.Equal(1211.84m, cuentas[2].Saldo);
        Assert.Equal(1211.84m, cuentas[3].Saldo);
        Assert.All(cuentas, AssertSaldoEsDepositosMasInteresMenosRetencion);

        // El libro: solo las dos cuentas que retuvieron tienen asiento de retención, y todo el libro cuadra.
        var asientos = await Db(mundo, db => db.AsientosContables.AsNoTracking().ToListAsync());
        decimal[] retenciones = [0.24m, 1.18m];
        Assert.Equal(retenciones, asientos.Where(a => a.Origen == "RTAH").Select(a => a.TotalDebe).Order());
        Assert.Equal(4, asientos.Count(a => a.Origen == "INAH"));
        Assert.All(asientos, a => Assert.True(a.EstaBalanceado));
        Assert.Equal(asientos.Sum(a => a.TotalDebe), asientos.Sum(a => a.TotalHaber));
    }

    [Fact]
    public async Task Journey_Retencion_ConfiguracionInvalidaSeRechazaSinDejarRastro_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("invalida");
        var usuario = mundo.Usuario;

        var vacio = await Send(mundo, new CrearGrupoImpuesto("GRUPO_VACIO", "sin tarifa", usuario));
        Exitoso(vacio, "grupo sin tarifa");
        var producto = await ProductoAsync(mundo, "E2E Ret Valido");

        // Fineract: un grupo necesita al menos un componente.
        await Rejected(mundo.Boot, () => Send(mundo, new CrearProductoAhorro(
            "E2E Grupo Vacio", "Vista", 12m, usuario, GrupoImpuestoId: vacio.Valor)), "ningún tramo");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearProductoAhorro(
            "E2E Grupo Inexistente", "Vista", 12m, usuario, GrupoImpuestoId: Guid.CreateVersion7())), "no encontrado");
        await Rejected(mundo.Boot, () => Send(mundo, new ActualizarRetencionProductoAhorro(
            producto, true, vacio.Valor, usuario)), "ningún tramo");
        await Rejected(mundo.Boot, () => Send(mundo, new ActualizarRetencionProductoAhorro(
            Guid.CreateVersion7(), true, null, usuario)), "no encontrado");

        // Cuentas inexistentes y tarifas mal puestas.
        await Rejected(mundo.Boot, () => Send(mundo, new ActualizarRetencionCuentaAhorro(
            Guid.CreateVersion7(), false, usuario)), "no encontrad");
        var renta = await GrupoPorNombreAsync(mundo, GrupoImpuesto.NombreRetencionRenta);
        await Rejected(mundo.Boot, () => Send(mundo, new CambiarTarifaImpuesto(
            renta, "Retención 3%", 3m, new DateOnly(2026, 10, 3), usuario)), "posterior a hoy");
        await Rejected(mundo.Boot, () => Send(mundo, new CambiarTarifaImpuesto(
            vacio.Valor, "Retención 3%", 3m, new DateOnly(2026, 12, 1), usuario)), "tramo abierto");
        await Rejected(mundo.Boot, () => Send(mundo, new CambiarTarifaImpuesto(
            renta, "Retención 3%", 3m, new DateOnly(2026, 12, 1), usuario, CuentaHaberCodigo: "9.9.99")), "9.9.99");

        // El producto válido sigue como estaba.
        var intacto = (await Send(mundo, new ListarProductosAhorro())).Valor.Single(p => p.Id == producto);
        Assert.True(intacto.RetieneImpuesto);
        Assert.Equal(renta, intacto.GrupoImpuestoId);
    }

    [Fact]
    public async Task Journey_Retencion_CambioDeTarifaYCopiaDeLaConfiguracionEnCuentasNuevas_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("tarifa");
        var usuario = mundo.Usuario;
        var renta = await GrupoPorNombreAsync(mundo, GrupoImpuesto.NombreRetencionRenta);

        // La tarifa de la renta pasa del 2 % al 3 % el 1 de diciembre; la del 2 % queda como historia.
        Exitoso(await Send(mundo, new CambiarTarifaImpuesto(renta, "Retención 3%", 3m, new DateOnly(2026, 12, 1), usuario)),
            "CambiarTarifaImpuesto");
        var tramos = (await Send(mundo, new ListarGruposImpuestos())).Valor.Single(g => g.Id == renta).Tramos;
        Assert.Equal(2, tramos.Count);
        Assert.Equal(new DateOnly(2026, 11, 30), tramos.Single(t => t.Porcentaje == 2m).VigenteHasta);
        Assert.Null(tramos.Single(t => t.Porcentaje == 3m).VigenteHasta);

        var producto = await ProductoAsync(mundo, "E2E Producto Cambiante", retiene: false);
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo);
        var efectivo = await EfectivoAsync(mundo);
        var antes = await CuentaAsync(mundo, socio, producto, efectivo, turno);

        // Al cambiar el producto solo cambian las cuentas que se abran desde ahora; la existente conserva lo suyo.
        Exitoso(await Send(mundo, new ActualizarRetencionProductoAhorro(producto, true, null, usuario)), "producto pasa a retener");
        var despues = await CuentaAsync(mundo, socio, producto, efectivo, turno);
        Assert.False((await LeerAsync(mundo, antes)).RetieneImpuesto);
        var nueva = await LeerAsync(mundo, despues);
        Assert.True(nueva.RetieneImpuesto);
        Assert.Equal(renta, nueva.GrupoImpuestoId);

        // Y si el producto deja de retener, la cuenta que ya copió el grupo sigue reteniendo.
        Exitoso(await Send(mundo, new ActualizarRetencionProductoAhorro(producto, false, null, usuario)), "producto deja de retener");
        var p = (await Send(mundo, new ListarProductosAhorro())).Valor.Single(x => x.Id == producto);
        Assert.False(p.RetieneImpuesto);
        Assert.Null(p.GrupoImpuestoId);
        Assert.True((await LeerAsync(mundo, despues)).RetieneImpuesto);

        // Con el interés del corte (2026-10-03, rige el 2 %): 1200 al 12 % por 30 días retiene 0,24 y solo a la cuenta nueva.
        await AntiguarAsync(mundo, antes, despues);
        Exitoso(await Send(mundo, new EjecutarInteresMensual(30, usuario)), "EjecutarInteresMensual");
        Assert.Equal(1211.84m, (await LeerAsync(mundo, antes)).Saldo);
        Assert.Equal(1211.60m, (await LeerAsync(mundo, despues)).Saldo);
    }

    [Fact]
    public async Task Journey_Retencion_UnaTarifaFuturaSeCorrigeAntesDeRegir_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("tarifa-futura");
        var usuario = mundo.Usuario;
        var grupo = await GrupoConTarifaAsync(mundo, "RETENCION_CORREGIBLE", 2m);

        // Se programa un 20 % por error de digitación...
        Exitoso(await Send(mundo, new CambiarTarifaImpuesto(grupo, "Retención 20%", 20m, new DateOnly(2026, 11, 1), usuario)),
            "tarifa errónea");

        // ... y se corrige antes de que rija, incluso con otra fecha de inicio: la errónea no deja rastro.
        Exitoso(await Send(mundo, new CambiarTarifaImpuesto(grupo, "Retención 2,5%", 2.5m, new DateOnly(2026, 10, 20), usuario)),
            "corrección");

        var tramos = (await Send(mundo, new ListarGruposImpuestos())).Valor.Single(g => g.Id == grupo).Tramos;
        Assert.Equal(2, tramos.Count);
        Assert.DoesNotContain(tramos, t => t.Porcentaje == 20m);
        Assert.Equal(new DateOnly(2026, 10, 19), tramos.Single(t => t.Porcentaje == 2m).VigenteHasta);
        var vigente = tramos.Single(t => t.Porcentaje == 2.5m);
        Assert.Equal(new DateOnly(2026, 10, 20), vigente.VigenteDesde);
        Assert.Null(vigente.VigenteHasta);

        // Una fecha de hoy hacia atrás sigue sin admitirse y no toca nada.
        var retroactiva = await Send(mundo, new CambiarTarifaImpuesto(grupo, "Retención 5%", 5m, new DateOnly(2026, 10, 3), usuario));
        Assert.False(retroactiva.EsExitoso);
        Assert.Equal(2, (await Send(mundo, new ListarGruposImpuestos())).Valor.Single(g => g.Id == grupo).Tramos.Count);
    }

    [Fact]
    public async Task Journey_Contabilidad_ElPrimerMovimientoDelMesSiguienteAbreSuPeriodo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync<FechaMesSiguiente>("mes-siguiente");

        // La base nace con el período del mes real en curso; se deja octubre como el último para simular el paso a noviembre.
        await Db(mundo, async db =>
        {
            db.PeriodosContables.RemoveRange(await db.PeriodosContables.ToListAsync());
            await db.SaveChangesAsync();
            db.PeriodosContables.Add(PeriodoContable.Crear(2026, 10));
            await db.SaveChangesAsync();
            return 0;
        });

        var producto = await ProductoAsync(mundo, "E2E Producto Noviembre");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo);
        var efectivo = await EfectivoAsync(mundo);

        // Dos aperturas con depósito el 2026-11-03: cada una asienta en un mes que aún no tiene período.
        await CuentaAsync(mundo, socio, producto, efectivo, turno);
        await CuentaAsync(mundo, socio, producto, efectivo, turno);

        var noviembre = Assert.Single(await Db(mundo, db => db.PeriodosContables.AsNoTracking()
            .Where(p => p.Anio == 2026 && p.Mes == 11).ToListAsync()));
        Assert.True(noviembre.Abierto);
        Assert.Equal(mundo.Usuario, noviembre.CreadoPor);
        var asientos = await Db(mundo, db => db.AsientosContables.AsNoTracking()
            .CountAsync(a => a.Fecha == new DateOnly(2026, 11, 3)));
        Assert.True(asientos >= 2, $"se esperaban asientos de noviembre y hay {asientos}");
    }

    [Fact]
    public async Task Journey_Retencion_DepositoAPlazoCopiaYLiquidaConSuGrupo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("dpf");
        var usuario = mundo.Usuario;
        var diez = await GrupoConTarifaAsync(mundo, "RETENCION_10", 10m);

        var producto = await Send(mundo, new CrearProductoAhorro("E2E PF Diez", "PlazoFijo", 6m, usuario,
            PlazoMeses: 3, GrupoImpuestoId: diez));
        Exitoso(producto, "producto a plazo fijo");

        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo);
        var efectivo = await EfectivoAsync(mundo);
        var dpf = await Send(mundo, new ConstituirDpf(socio, producto.Valor, 1000m, 90, efectivo, turno, usuario));
        Exitoso(dpf, "ConstituirDpf");

        var constituido = await LeerAsync(mundo, dpf.Valor);
        Assert.True(constituido.RetieneImpuesto);
        Assert.Equal(diez, constituido.GrupoImpuestoId);

        await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.SingleAsync(x => x.Id == dpf.Valor);
            db.Entry(c).Property(x => x.FechaApertura).CurrentValue = new DateOnly(2026, 6, 1);
            db.Entry(c).Property(x => x.FechaUltimoInteres).CurrentValue = new DateOnly(2026, 6, 1);
            db.Entry(c).Property(x => x.FechaVencimiento).CurrentValue = new DateOnly(2026, 8, 30);
            await db.SaveChangesAsync();
            return 0;
        });

        var liquidacion = await Send(mundo, new LiquidarDpf(dpf.Valor, efectivo, turno, usuario));
        Exitoso(liquidacion, "LiquidarDpf");

        // 124 días al 6 %: bruto 20,38. Con el 10 % la retención es 2,04 (con el 2 % por omisión sería 0,41).
        Assert.Equal(1018.34m, liquidacion.Valor);
        var cerrada = await LeerAsync(mundo, dpf.Valor);
        Assert.Equal(2.04m, Suma(cerrada, TipoMovimientoAhorro.Retencion));
        Assert.Equal(20.38m, Suma(cerrada, TipoMovimientoAhorro.Interes));
    }
}
