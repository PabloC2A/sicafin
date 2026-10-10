using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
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
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 27): fase 3 del plan Fineract (cargos) sobre la base real cifrada. Los cargos del
/// catálogo se asocian al producto; la cuenta toma su foto al abrirse (activación), cobra la comisión de cada retiro y
/// los vencidos se cobran con el reloj. Invariante: la libreta, los cargos y los asientos cuentan lo mismo.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys27Tests : E2EJourneyTest
{
    /// <summary>Reloj de la jornada: avanza con el día operativo, como pasaría con el sistema en marcha.</summary>
    private sealed class Reloj : IFechaOperativa
    {
        public DateOnly Dia { get; set; } = new(2026, 10, 3);
        public DateOnly Hoy => Dia;
        public DateTime Ahora => Dia.ToDateTime(new TimeOnly(12, 0));
    }

    private const string ClaveAdmin = "E2E-admin-local-2026";
    private const string CuentaIngreso = "5.4.90.05.10";

    private sealed class Mundo(BootstrapResult boot, Reloj reloj)
    {
        public BootstrapResult Boot { get; } = boot;
        public Reloj Reloj { get; } = reloj;
        public SesionDto Sesion { get; set; } = null!;
        public string Usuario => Sesion.Codigo;
    }

    private async Task<Mundo> MundoLogueadoAsync(string nombre)
    {
        var reloj = new Reloj();
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e27-{nombre}-" + Guid.NewGuid().ToString("N"));
        var boot = Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E27-{nombre}-local",
            claveAdminOverride: ClaveAdmin,
            rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa>(reloj)), dir);

        var mundo = new Mundo(boot, reloj);
        using var login = boot.Services.CreateScope();
        var mediador = login.ServiceProvider.GetRequiredService<IMediator>();
        var sesion = login.ServiceProvider.GetRequiredService<SesionActual>();
        var vm = new LoginViewModel(mediador, sesion) { CodigoCajero = "admin", Password = ClaveAdmin };
        SesionDto? dto = null;
        vm.LoginSucceeded += d => dto = d;
        await vm.LoginCommand.ExecuteAsync(null);
        Assert.NotNull(dto);
        mundo.Sesion = dto!;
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

    /// <summary>El período de cada fecha de la jornada tiene que existir; no se depende del reloj real.</summary>
    private static async Task AsegurarPeriodoAsync(Mundo mundo, int anio, int mes) =>
        await Db(mundo, async db =>
        {
            if (!await db.PeriodosContables.AnyAsync(p => p.Anio == anio && p.Mes == mes))
            {
                db.PeriodosContables.Add(PeriodoContable.Crear(anio, mes));
                await db.SaveChangesAsync();
            }

            return 0;
        });

    private static async Task AvanzarAsync(Mundo mundo, DateOnly dia)
    {
        await AsegurarPeriodoAsync(mundo, dia.Year, dia.Month);
        mundo.Reloj.Dia = dia;
    }

    private static async Task<Guid> SocioActivoAsync(Mundo mundo, string cedula)
    {
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(cedula, "Cedula", "E2E", "Cargos", sucursalId, mundo.Usuario));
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

    private static async Task<Guid> CargoAsync(Mundo mundo, string nombre, decimal monto, string momento,
        string? calculo = null, int? mes = null, int? dia = null, int? intervalo = null, string? cuentaIngreso = null)
    {
        var cargo = await Send(mundo, new CrearCargo(nombre, monto, "Ahorro", momento, mundo.Usuario,
            TipoCalculo: calculo, MesCobro: mes, DiaCobro: dia, Intervalo: intervalo, CuentaIngresoCodigo: cuentaIngreso));
        Exitoso(cargo, $"CrearCargo {nombre}");
        return cargo.Valor;
    }

    private static async Task<Guid> ProductoAsync(Mundo mundo, string nombre, params Guid[] cargos)
    {
        var producto = await Send(mundo, new CrearProductoAhorro(nombre, "Vista", 0m, mundo.Usuario));
        Exitoso(producto, $"CrearProductoAhorro {nombre}");
        foreach (var cargo in cargos)
            Exitoso(await Send(mundo, new AsociarCargoAProductoAhorro(producto.Valor, cargo, mundo.Usuario)),
                "AsociarCargoAProductoAhorro");
        return producto.Valor;
    }

    private static async Task<Guid> AbrirCuentaAsync(
        Mundo mundo, Guid socio, Guid producto, Guid efectivo, Guid turno, decimal deposito)
    {
        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socio, producto, mundo.Usuario,
            DepositoInicial: deposito, MedioPagoId: efectivo, TurnoId: turno));
        Exitoso(cuenta, "AbrirCuentaAhorro");
        return cuenta.Valor;
    }

    private static Task<CuentaAhorro> LeerAsync(Mundo mundo, Guid id) =>
        Db(mundo, db => db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == id));

    private static async Task<IReadOnlyList<CargoCuentaAhorroDto>> CargosAsync(Mundo mundo, Guid cuenta)
    {
        var r = await Send(mundo, new ListarCargosCuentaAhorro(cuenta));
        Exitoso(r, "ListarCargosCuentaAhorro");
        return r.Valor;
    }

    private static decimal Suma(CuentaAhorro cuenta, TipoMovimientoAhorro tipo) =>
        cuenta.Movimientos.Where(m => m.Tipo == tipo).Sum(m => m.Monto);

    // ---- Recorrido completo: activación, comisión de retiro y cargo mensual --------------------------

    [Fact]
    public async Task Journey_Cargos_ActivacionRetiroYMensual_LibretaCargosYAsientosCuentanLoMismo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("ciclo");
        var activacion = await CargoAsync(mundo, "E2E Activación", 2.50m, "ActivacionCuenta", cuentaIngreso: CuentaIngreso);
        var comision = await CargoAsync(mundo, "E2E Comisión retiro 1%", 1m, "Retiro", calculo: "PorcentajeDelMonto");
        var mensual = await CargoAsync(mundo, "E2E Mantenimiento", 1m, "Mensual", mes: 1, dia: 15, intervalo: 1);
        var producto = await ProductoAsync(mundo, "E2E Con cargos", activacion, comision, mensual);

        var listado = (await Send(mundo, new ListarProductosAhorro())).Valor.Single(p => p.Id == producto);
        Assert.Equal(3, listado.CargoIds!.Count);

        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo);
        var efectivo = await EfectivoAsync(mundo);

        // Apertura (3 de octubre): el depósito de 100 paga la activación de 2,50.
        var cuentaId = await AbrirCuentaAsync(mundo, socio, producto, efectivo, turno, 100m);
        var abierta = await LeerAsync(mundo, cuentaId);
        Assert.Equal(97.50m, abierta.Saldo);

        var cargos = await CargosAsync(mundo, cuentaId);
        Assert.Equal(3, cargos.Count);
        var cobradoAlAbrir = cargos.Single(c => c.Momento == "ActivacionCuenta");
        Assert.Equal("Pagado", cobradoAlAbrir.Estado);
        Assert.Equal(2.50m, cobradoAlAbrir.MontoPagado);
        Assert.Equal(new DateOnly(2026, 10, 15), cargos.Single(c => c.Momento == "Mensual").FechaVencimiento);
        Assert.Equal("Activo", cargos.Single(c => c.Momento == "Retiro").Estado);

        // Retiro de 40: comisión del 1 % = 0,40, en la misma operación.
        Exitoso(await Send(mundo, new RetirarAhorro(cuentaId, 40m, efectivo, mundo.Usuario, turno)), "RetirarAhorro");
        Assert.Equal(57.10m, (await LeerAsync(mundo, cuentaId)).Saldo);
        Assert.Equal(0.40m, (await CargosAsync(mundo, cuentaId)).Single(c => c.Momento == "Retiro").MontoPagado);

        // 20 de octubre: venció el mantenimiento del 15. La corrida lo cobra una sola vez.
        await AvanzarAsync(mundo, new DateOnly(2026, 10, 20));
        var primera = await Send(mundo, new PagarCargosVencidosAhorro(mundo.Usuario));
        Exitoso(primera, "PagarCargosVencidosAhorro 20-oct");
        Assert.Equal(new ResumenCargosVencidos(1, 0, 1m), primera.Valor);
        Assert.Equal(56.10m, (await LeerAsync(mundo, cuentaId)).Saldo);
        Assert.Equal(new DateOnly(2026, 11, 15), (await CargosAsync(mundo, cuentaId)).Single(c => c.Momento == "Mensual").FechaVencimiento);

        var repetida = await Send(mundo, new PagarCargosVencidosAhorro(mundo.Usuario));
        Exitoso(repetida, "PagarCargosVencidosAhorro repetida");
        Assert.Equal(0, repetida.Valor.Cobros);
        Assert.Equal(56.10m, (await LeerAsync(mundo, cuentaId)).Saldo);

        // 20 de diciembre: venció noviembre y diciembre sin que corriera la tarea: se ponen al día los dos.
        await AsegurarPeriodoAsync(mundo, 2026, 11);
        await AvanzarAsync(mundo, new DateOnly(2026, 12, 20));
        var alDia = await Send(mundo, new PagarCargosVencidosAhorro(mundo.Usuario));
        Exitoso(alDia, "PagarCargosVencidosAhorro 20-dic");
        Assert.Equal(new ResumenCargosVencidos(2, 0, 2m), alDia.Valor);

        var final = await LeerAsync(mundo, cuentaId);
        Assert.Equal(54.10m, final.Saldo);
        var mensualFinal = (await CargosAsync(mundo, cuentaId)).Single(c => c.Momento == "Mensual");
        Assert.Equal(new DateOnly(2027, 1, 15), mensualFinal.FechaVencimiento);
        Assert.Equal(3m, mensualFinal.MontoPagado);

        // Invariante 1: la libreta es depósitos − retiros − cargos (sin interés ni retención en este producto).
        Assert.Equal(
            Suma(final, TipoMovimientoAhorro.Deposito) - Suma(final, TipoMovimientoAhorro.Retiro)
            - Suma(final, TipoMovimientoAhorro.Cargo),
            final.Saldo);
        Assert.Equal(5.90m, Suma(final, TipoMovimientoAhorro.Cargo));

        // Invariante 2: cada cargo cobrado es un abono del cargo y un asiento balanceado por el mismo monto.
        var totalAbonos = (await CargosAsync(mundo, cuentaId)).Sum(c => c.MontoPagado);
        Assert.Equal(5.90m, totalAbonos);

        var asientos = await Db(mundo, db => db.AsientosContables.AsNoTracking()
            .Where(a => a.OrigenId == cuentaId).ToListAsync());
        Assert.All(asientos, a => Assert.True(a.EstaBalanceado, $"asiento {a.Numero} descuadrado"));
        var asientosDeCargos = asientos.Where(a => a.Origen == "NDAH").ToList();
        Assert.Equal(5, asientosDeCargos.Count);
        Assert.Equal(5.90m, asientosDeCargos.Sum(a => a.Partidas.Sum(p => p.Debe)));
        Assert.Equal(5.90m, asientosDeCargos.Sum(a => a.Partidas.Sum(p => p.Haber)));

        // La activación acredita la cuenta de ingreso propia del cargo; el resto, el mapeo de la operación.
        var deActivacion = asientosDeCargos.Single(a => a.Detalle.Contains("E2E Activación"));
        Assert.Contains(deActivacion.Partidas, p => p.CuentaCodigo == CuentaIngreso && p.Haber == 2.50m);
        Assert.DoesNotContain(asientosDeCargos.Where(a => a.Id != deActivacion.Id).SelectMany(a => a.Partidas),
            p => p.CuentaCodigo == CuentaIngreso);

        // Se da de baja el mantenimiento (al día): ya no se cobra en las corridas siguientes.
        Exitoso(await Send(mundo, new InactivarCargoCuentaAhorro(mensualFinal.Id, mundo.Usuario)), "InactivarCargoCuentaAhorro");
        await AsegurarPeriodoAsync(mundo, 2027, 1);
        await AvanzarAsync(mundo, new DateOnly(2027, 2, 1));
        var sinCobros = await Send(mundo, new PagarCargosVencidosAhorro(mundo.Usuario));
        Exitoso(sinCobros, "PagarCargosVencidosAhorro 1-feb");
        Assert.Equal(0, sinCobros.Valor.Cobros);
        Assert.Equal(54.10m, (await LeerAsync(mundo, cuentaId)).Saldo);
        Assert.Equal("Inactivo", (await CargosAsync(mundo, cuentaId)).Single(c => c.Momento == "Mensual").Estado);
    }

    // ---- Reglas: lo que se rechaza y lo que queda como estaba ------------------------------------------

    [Fact]
    public async Task Journey_Cargos_ReglasDelProductoYDeLaCuenta_SeRechazanSinDejarRastro_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("reglas");
        var usuario = mundo.Usuario;
        var activacion = await CargoAsync(mundo, "E2E Activación 5", 5m, "ActivacionCuenta");
        var anual = await CargoAsync(mundo, "E2E Anual", 12m, "Anual", mes: 12, dia: 31);
        var otroAnual = await CargoAsync(mundo, "E2E Anual B", 8m, "Anual", mes: 6, dia: 30);
        var seguro = await CargoAsync(mundo, "E2E Seguro", 12m, "FechaEspecifica");
        var producto = await ProductoAsync(mundo, "E2E Reglas", activacion);

        // Producto: un solo cargo anual, sin duplicados, y los que no son de ahorros no entran.
        Exitoso(await Send(mundo, new AsociarCargoAProductoAhorro(producto, anual, usuario)), "asociar anual");
        await Rejected(mundo.Boot, () => Send(mundo, new AsociarCargoAProductoAhorro(producto, otroAnual, usuario)),
            "un solo cargo anual");
        await Rejected(mundo.Boot, () => Send(mundo, new AsociarCargoAProductoAhorro(producto, anual, usuario)),
            "ya está asociado");
        var deCliente = await Send(mundo, new CrearCargo("E2E Inscripción", 5m, "Cliente", "Inscripcion", usuario));
        Exitoso(deCliente, "CrearCargo cliente");
        await Rejected(mundo.Boot, () => Send(mundo, new AsociarCargoAProductoAhorro(producto, deCliente.Valor, usuario)),
            "no es un cargo de ahorros");

        // Catálogo: un cargo en uso por un producto no se desactiva.
        await Rejected(mundo.Boot, () => Send(mundo, new DesactivarCargo(activacion, usuario)),
            "asociado a productos de ahorro");

        // Cargo mal configurado: porcentaje fuera de retiro/inactividad, anual sin calendario, cuenta que no existe.
        await Rejected(mundo.Boot, () => Send(mundo, new CrearCargo("E2E Mal 1", 2m, "Ahorro", "Mensual", usuario,
            TipoCalculo: "PorcentajeDelMonto", MesCobro: 1, DiaCobro: 1, Intervalo: 1)), "porcentaje solo se admite");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearCargo("E2E Mal 2", 2m, "Ahorro", "Anual", usuario)),
            "mes");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearCargo("E2E Mal 3", 2m, "Ahorro", "Retiro", usuario,
            CuentaIngresoCodigo: "9.9.99.99.99")), "no existe");

        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo);
        var efectivo = await EfectivoAsync(mundo);

        // Un depósito de 3 no cubre la activación de 5: la cuenta no se abre.
        await Rejected(mundo.Boot, () => Send(mundo, new AbrirCuentaAhorro(socio, producto, usuario,
            DepositoInicial: 3m, MedioPagoId: efectivo, TurnoId: turno)), "no cubre los cargos de activación",
            allowedChanges: ["SecuenciasCuenta"]);

        var cuentaId = await AbrirCuentaAsync(mundo, socio, producto, efectivo, turno, 20m);
        Assert.Equal(15m, (await LeerAsync(mundo, cuentaId)).Saldo);
        var cargos = await CargosAsync(mundo, cuentaId);
        Assert.Equal(2, cargos.Count);   // activación (pagada) y anual; el de fecha específica no se asigna solo
        Assert.Equal(new DateOnly(2026, 12, 31), cargos.Single(c => c.Momento == "Anual").FechaVencimiento);

        // Foto: cambiar el catálogo no cambia lo que la cuenta ya pactó.
        Exitoso(await Send(mundo, new ActualizarCargo(activacion, 9.99m, usuario)), "ActualizarCargo");
        var activacionDeLaCuenta = (await CargosAsync(mundo, cuentaId)).Single(c => c.Momento == "ActivacionCuenta");
        Assert.Equal(5m, activacionDeLaCuenta.Valor);

        // Cuenta: sin segundo anual, sin activación posterior, el de fecha específica exige su fecha.
        await Rejected(mundo.Boot, () => Send(mundo, new AsignarCargoACuentaAhorro(cuentaId, otroAnual, usuario)),
            "solo se admite uno por cuenta");
        await Rejected(mundo.Boot, () => Send(mundo, new AsignarCargoACuentaAhorro(cuentaId, anual, usuario)),
            "ya tiene el cargo");
        await Rejected(mundo.Boot, () => Send(mundo, new AsignarCargoACuentaAhorro(cuentaId, activacion, usuario)),
            "se cobra al abrir la cuenta");
        await Rejected(mundo.Boot, () => Send(mundo, new AsignarCargoACuentaAhorro(cuentaId, seguro, usuario)),
            "exige la fecha");

        // Cobro manual y exoneración del cargo de fecha específica.
        var puntual = await Send(mundo, new AsignarCargoACuentaAhorro(cuentaId, seguro, usuario,
            FechaVencimiento: new DateOnly(2026, 10, 5)));
        Exitoso(puntual, "asignar seguro");
        var otro = await Send(mundo, new AsignarCargoACuentaAhorro(cuentaId, seguro, usuario,
            FechaVencimiento: new DateOnly(2026, 10, 6)));
        Exitoso(otro, "asignar seguro (otra fecha)");

        Exitoso(await Send(mundo, new PagarCargoCuentaAhorro(puntual.Valor, usuario, 4m)), "cobro parcial");
        var parcial = (await CargosAsync(mundo, cuentaId)).Single(c => c.Id == puntual.Valor);
        Assert.Equal(8m, parcial.MontoPendiente);
        Exitoso(await Send(mundo, new PagarCargoCuentaAhorro(puntual.Valor, usuario)), "cobro del resto");
        Assert.Equal("Pagado", (await CargosAsync(mundo, cuentaId)).Single(c => c.Id == puntual.Valor).Estado);
        Assert.Equal(3m, (await LeerAsync(mundo, cuentaId)).Saldo);   // 15 − 12
        await Rejected(mundo.Boot, () => Send(mundo, new PagarCargoCuentaAhorro(puntual.Valor, usuario)),
            "Pagado");

        // El segundo seguro (12) no cabe en el saldo (3): el cobro se rechaza, la cuenta queda igual; se exonera.
        await Rejected(mundo.Boot, () => Send(mundo, new PagarCargoCuentaAhorro(otro.Valor, usuario)), "Saldo insuficiente");
        await Rejected(mundo.Boot, () => Send(mundo, new ExonerarCargoCuentaAhorro(otro.Valor, " ", usuario)), "motivo");
        Exitoso(await Send(mundo, new ExonerarCargoCuentaAhorro(otro.Valor, "Cortesía de gerencia", usuario)), "exonerar");
        var exonerado = (await CargosAsync(mundo, cuentaId)).Single(c => c.Id == otro.Valor);
        Assert.Equal("Exonerado", exonerado.Estado);
        Assert.Equal(12m, exonerado.MontoExonerado);
        Assert.Equal(3m, (await LeerAsync(mundo, cuentaId)).Saldo);

        // El cargo anual se puede dar de baja (al día) y entonces se puede asignar otro anual.
        var anualDeLaCuenta = (await CargosAsync(mundo, cuentaId)).Single(c => c.Momento == "Anual");
        Exitoso(await Send(mundo, new InactivarCargoCuentaAhorro(anualDeLaCuenta.Id, usuario)), "inactivar anual");
        Exitoso(await Send(mundo, new AsignarCargoACuentaAhorro(cuentaId, otroAnual, usuario)), "otro anual tras la baja");

        // Quitar el cargo del producto lo libera para desactivarlo; la cuenta existente no cambia.
        Exitoso(await Send(mundo, new QuitarCargoDeProductoAhorro(producto, activacion, usuario)), "quitar");
        Exitoso(await Send(mundo, new DesactivarCargo(activacion, usuario)), "desactivar");
        await Rejected(mundo.Boot, () => Send(mundo, new AsociarCargoAProductoAhorro(producto, activacion, usuario)),
            "no está activo");
        Assert.Contains(await CargosAsync(mundo, cuentaId), c => c.Momento == "ActivacionCuenta" && c.Estado == "Pagado");
    }

    // ---- El cierre diario cobra los vencidos ------------------------------------------------------------

    [Fact]
    public async Task Journey_Cargos_ElCierreDiarioCobraLosVencidos_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cierre");
        var seguro = await CargoAsync(mundo, "E2E Seguro diario", 6m, "FechaEspecifica", cuentaIngreso: CuentaIngreso);
        var producto = await ProductoAsync(mundo, "E2E Cierre");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo);
        var efectivo = await EfectivoAsync(mundo);
        var cuentaId = await AbrirCuentaAsync(mundo, socio, producto, efectivo, turno, 50m);

        Exitoso(await Send(mundo, new AsignarCargoACuentaAhorro(cuentaId, seguro, mundo.Usuario,
            FechaVencimiento: new DateOnly(2026, 10, 10))), "asignar seguro");

        await AvanzarAsync(mundo, new DateOnly(2026, 10, 9));
        var antes = await Send(mundo, new ProcesarCierreDiarioSistema(mundo.Usuario));
        Exitoso(antes, "cierre 9-oct");
        Assert.Equal(0, antes.Valor.CargosCobrados);
        Assert.Equal(50m, (await LeerAsync(mundo, cuentaId)).Saldo);

        await AvanzarAsync(mundo, new DateOnly(2026, 10, 10));
        var cierre = await Send(mundo, new ProcesarCierreDiarioSistema(mundo.Usuario));
        Exitoso(cierre, "cierre 10-oct");
        Assert.Equal(1, cierre.Valor.CargosCobrados);
        Assert.Equal(0, cierre.Valor.CargosSinSaldo);
        Assert.Equal(44m, (await LeerAsync(mundo, cuentaId)).Saldo);

        // El mismo cierre otra vez no cobra de nuevo.
        var repetido = await Send(mundo, new ProcesarCierreDiarioSistema(mundo.Usuario));
        Exitoso(repetido, "cierre repetido");
        Assert.Equal(0, repetido.Valor.CargosCobrados);
        Assert.Equal(44m, (await LeerAsync(mundo, cuentaId)).Saldo);
    }
}
