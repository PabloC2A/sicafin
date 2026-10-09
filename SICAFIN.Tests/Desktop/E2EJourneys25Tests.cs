using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 25): fase 1 del plan Fineract (núcleo contable) sobre la base real cifrada:
/// roles contables por producto con cuenta por canal de pago, actividades financieras, asientos generados por rol,
/// cierre contable y tipo de contabilidad del producto. Verifica migraciones, índices únicos y que un rechazo no deje
/// cambios a medias.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys25Tests : E2EJourneyTest
{
    private sealed class FechaPrueba : IFechaOperativa
    {
        public DateOnly Hoy => new(2026, 10, 3);
        public DateTime Ahora => new(2026, 10, 3, 12, 0, 0);
    }

    private const string ClaveAdmin = "E2E-admin-local-2026";

    private sealed class Mundo(BootstrapResult boot)
    {
        public BootstrapResult Boot { get; } = boot;
        public SesionDto Sesion { get; set; } = null!;
        public string Usuario => Sesion.Codigo;
    }

    private BootstrapResult Arrancar(string nombre)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e25-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E25-{nombre}-local",
            claveAdminOverride: ClaveAdmin,
            rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa, FechaPrueba>()), dir);
    }

    private async Task<Mundo> MundoLogueadoAsync(string nombre)
    {
        var mundo = new Mundo(Arrancar(nombre));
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

    private static Task<Guid> SucursalAsync(Mundo mundo) =>
        Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));

    /// <summary>El período de la fecha de prueba tiene que existir y estar abierto; no se depende del reloj real.</summary>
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

    /// <summary>
    /// Asienta por rol con los repositorios reales y guarda como lo hace un manejador: el asiento solo persiste si el
    /// contabilizador lo aceptó.
    /// </summary>
    private static async Task<Resultado<int?>> ContabilizarAsync(
        Mundo mundo, Guid sucursalId, Guid productoId, Guid medioPagoId,
        LadoContable debe, LadoContable haber, decimal monto, DateOnly fecha, bool invertir = false)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var r = await Contabilizador.ContabilizarPorRolesAsync(
            sp.GetRequiredService<IAsientoRepositorio>(),
            sp.GetRequiredService<ICuentaContableRepositorio>(),
            sp.GetRequiredService<IPeriodoRepositorio>(),
            sp.GetRequiredService<IMapeoRolProductoRepositorio>(),
            sp.GetRequiredService<IMapeoActividadFinancieraRepositorio>(),
            sp.GetRequiredService<ICierreContableRepositorio>(),
            sucursalId, productoId, medioPagoId, debe, haber, monto,
            "Movimiento E2E", null, mundo.Usuario, Guid.CreateVersion7(), "DEAH", fecha, CancellationToken.None, invertir);

        if (r.EsExitoso && r.Valor is not null)
            await sp.GetRequiredService<IUnitOfWork>().GuardarCambiosAsync(CancellationToken.None);
        return r;
    }

    private static Task<AsientoContable> AsientoAsync(Mundo mundo, int numero) =>
        Db(mundo, db => db.AsientosContables.AsNoTracking().SingleAsync(a => a.Numero == numero));

    private static async Task CrearBancosAsync(Mundo mundo)
    {
        // El plan semilla no trae bancos: se crea con la jerarquía real 1.1.03 → 1.1.03.05 → 1.1.03.05.05.
        var u = mundo.Usuario;
        Exitoso(await Send(mundo, new CrearCuentaContable("1.1.03", "BANCOS", false, u)), "cuenta 1.1.03");
        Exitoso(await Send(mundo, new CrearCuentaContable("1.1.03.05", "BANCOS NACIONALES", false, u)), "cuenta 1.1.03.05");
        Exitoso(await Send(mundo, new CrearCuentaContable("1.1.03.05.05", "BANCO E2E", true, u)), "cuenta 1.1.03.05.05");
    }

    [Fact]
    public async Task Journey_RolesPorProducto_ConfiguracionYAsientosReales_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("roles");
        var usuario = mundo.Usuario;
        var sucursalId = await SucursalAsync(mundo);
        var fecha = new DateOnly(2026, 10, 3);
        await AsegurarPeriodoAsync(mundo, 2026, 10);
        await CrearBancosAsync(mundo);

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Roles", "Vista", 2.5m, usuario));
        Exitoso(producto, "CrearProductoAhorro");
        var sinConfigurar = await Send(mundo, new CrearProductoAhorro("E2E Vista Sin Mapeos", "Vista", 2.5m, usuario));
        Exitoso(sinConfigurar, "CrearProductoAhorro sin mapeos");

        var (transferenciaId, chequeId) = await Db(mundo, db => Task.FromResult((
            db.MediosPago.Single(m => m.Nombre == "Transferencia").Id,
            db.MediosPago.Single(m => m.Nombre == "Cheque").Id)));

        // --- Configuración: cuenta por defecto, cuenta por canal y control ---
        var fondos = await Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", null, usuario));
        Exitoso(fondos, "ReferenciaFondos por defecto");
        Exitoso(await Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.ReferenciaFondos, "1.1.03.05.05", transferenciaId, usuario)), "ReferenciaFondos por transferencia");
        Exitoso(await Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.Control, "2.1.01.35.05", null, usuario)), "Control");

        // --- Rechazos: ninguno deja cambios en la base ---
        await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.Control, "1.1.01.05.05", null, usuario)), "admite");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.TransferenciasEnSuspenso, "1.1.01.05.05", null, usuario)), "admite");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.Control, "2.1.01.35.05", null, usuario)), "Ya existe");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.Control, "2.1.01.35.05", transferenciaId, usuario)), "canal de pago");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoRolProducto(
            Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05", null, usuario)), "no encontrado");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Guid.CreateVersion7(), usuario)), "no encontrado");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.InteresSobreAhorros, "9.9.99", null, usuario)), "no existe");

        // --- Lectura: el canal por defecto se expone como nulo ---
        var lista = await Send(mundo, new ListarMapeosRolProducto(producto.Valor));
        Exitoso(lista, "ListarMapeosRolProducto");
        Assert.Equal(3, lista.Valor.Count);
        Assert.Contains(lista.Valor, m => m.Rol == "ReferenciaFondos" && m.MedioPagoId is null && m.CuentaCodigo == "1.1.01.05.05");
        Assert.Contains(lista.Valor, m => m.Rol == "ReferenciaFondos" && m.MedioPagoId == transferenciaId && m.CuentaCodigo == "1.1.03.05.05");
        Assert.Contains(lista.Valor, m => m.Rol == "Control" && m.CuentaCodigo == "2.1.01.35.05");
        Assert.Empty((await Send(mundo, new ListarMapeosRolProducto(sinConfigurar.Valor))).Valor);

        // --- Asientos reales: el canal elige la cuenta de fondos ---
        var porBanco = await ContabilizarAsync(mundo, sucursalId, producto.Valor, transferenciaId,
            RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control, 125.50m, fecha);
        Exitoso(porBanco, "depósito por transferencia");
        var asientoBanco = await AsientoAsync(mundo, porBanco.Valor!.Value);
        Assert.True(asientoBanco.EstaBalanceado);
        Assert.Contains(asientoBanco.Partidas, p => p.CuentaCodigo == "1.1.03.05.05" && p.Debe == 125.50m && p.Haber == 0m);
        Assert.Contains(asientoBanco.Partidas, p => p.CuentaCodigo == "2.1.01.35.05" && p.Haber == 125.50m && p.Debe == 0m);

        var porCheque = await ContabilizarAsync(mundo, sucursalId, producto.Valor, chequeId,
            RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control, 40m, fecha);
        Exitoso(porCheque, "depósito en cheque (sin cuenta de canal)");
        var asientoCheque = await AsientoAsync(mundo, porCheque.Valor!.Value);
        Assert.Contains(asientoCheque.Partidas, p => p.CuentaCodigo == "1.1.01.05.05" && p.Debe == 40m);

        var reverso = await ContabilizarAsync(mundo, sucursalId, producto.Valor, transferenciaId,
            RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control, 125.50m, fecha, invertir: true);
        Exitoso(reverso, "reverso del depósito por transferencia");
        var asientoReverso = await AsientoAsync(mundo, reverso.Valor!.Value);
        Assert.Contains(asientoReverso.Partidas, p => p.CuentaCodigo == "1.1.03.05.05" && p.Haber == 125.50m);
        Assert.Contains(asientoReverso.Partidas, p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == 125.50m);

        // Sin cuentas configuradas no hay asiento: el rechazo no deja nada en la base.
        await Rejected(mundo.Boot, () => ContabilizarAsync(mundo, sucursalId, sinConfigurar.Valor, chequeId,
            RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control, 10m, fecha), "no tiene cuenta para el rol");

        // --- Corregir una cuenta mal asignada: solo cambia lo futuro, la historia se conserva ---
        Exitoso(await Send(mundo, new ActualizarMapeoRolProducto(fondos.Valor, "1.1.03.05.05", usuario)), "ActualizarMapeoRolProducto");
        await Rejected(mundo.Boot, () => Send(mundo, new ActualizarMapeoRolProducto(
            fondos.Valor, "2.1.01.35.05", usuario)), "admite");
        await Rejected(mundo.Boot, () => Send(mundo, new ActualizarMapeoRolProducto(
            Guid.CreateVersion7(), "1.1.01.05.05", usuario)), "no encontrado");

        var despues = await ContabilizarAsync(mundo, sucursalId, producto.Valor, chequeId,
            RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control, 10m, fecha);
        Exitoso(despues, "depósito tras corregir la cuenta por defecto");
        Assert.Contains((await AsientoAsync(mundo, despues.Valor!.Value)).Partidas,
            p => p.CuentaCodigo == "1.1.03.05.05" && p.Debe == 10m);
        Assert.Contains((await AsientoAsync(mundo, porCheque.Valor!.Value)).Partidas,
            p => p.CuentaCodigo == "1.1.01.05.05" && p.Debe == 40m);

        var persistido = await Db(mundo, db => db.MapeosRolProducto.AsNoTracking().SingleAsync(m => m.Id == fondos.Valor));
        Assert.Equal("1.1.03.05.05", persistido.CuentaCodigo);
        Assert.Equal(usuario, persistido.ModificadoPor);
        Assert.NotNull(persistido.ModificadoEn);

        // --- Invariante de dinero: todo el libro cuadra ---
        var (debe, haber) = await Db(mundo, async db =>
        {
            var todos = await db.AsientosContables.AsNoTracking().ToListAsync();
            return (todos.Sum(a => a.TotalDebe), todos.Sum(a => a.TotalHaber));
        });
        Assert.Equal(debe, haber);

        // --- Una cuenta asignada a un mapeo no se puede desactivar (Fineract: PRODUCT_MAPPING) ---
        Exitoso(await Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.InteresSobreAhorros, "4.1.01.15.05", null, usuario)), "InteresSobreAhorros");
        await Rejected(mundo.Boot, () => Send(mundo, new DesactivarCuentaContable("4.1.01.15.05", usuario)), "mapeo");
        Exitoso(await Send(mundo, new CrearCuentaContable("1.1.03.05.10", "BANCO LIBRE", true, usuario)), "cuenta libre");
        Exitoso(await Send(mundo, new DesactivarCuentaContable("1.1.03.05.10", usuario)), "desactivar cuenta sin mapeo");

        // --- El índice único existe en la base real (no solo en la validación) ---
        var duplicado = await Assert.ThrowsAsync<DbUpdateException>(() => Db(mundo, async db =>
        {
            db.MapeosRolProducto.Add(MapeoRolProducto.Crear(producto.Valor, RolContableAhorro.Control, "2.1.01.35.10"));
            return await db.SaveChangesAsync();
        }));
        Assert.Contains("UNIQUE", duplicado.InnerException?.Message ?? duplicado.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Journey_ActividadesFinancieras_SemillaActualizarYEliminar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("actividades");
        var usuario = mundo.Usuario;
        var sucursalId = await SucursalAsync(mundo);
        var fecha = new DateOnly(2026, 10, 3);
        await AsegurarPeriodoAsync(mundo, 2026, 10);

        // La caja de ventanilla viene sembrada.
        var inicial = await Send(mundo, new ListarMapeosActividadFinanciera());
        Exitoso(inicial, "ListarMapeosActividadFinanciera");
        Assert.Equal("1.1.01.05.05", inicial.Valor.Single(a => a.Actividad == "EfectivoVentanilla").CuentaCodigo);

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Actividades", "Vista", 2.5m, usuario));
        Exitoso(producto, "CrearProductoAhorro");
        Exitoso(await Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.Control, "2.1.01.35.05", null, usuario)), "Control");

        // Alta con el tipo de cuenta correcto; los rechazos no dejan rastro.
        var transferencia = await Send(mundo, new CrearMapeoActividadFinanciera(
            ActividadFinanciera.PasivoTransferencia, "2.5.90.90.10", usuario));
        Exitoso(transferencia, "PasivoTransferencia");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoActividadFinanciera(
            ActividadFinanciera.PasivoTransferencia, "2.5.90.90.20", usuario)), "Ya existe");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoActividadFinanciera(
            ActividadFinanciera.EfectivoBovedaPrincipal, "2.1.01.35.05", usuario)), "admite");

        // Transferencia entre cuentas: la actividad financiera es uno de los lados del asiento.
        var transfer = await ContabilizarAsync(mundo, sucursalId, producto.Valor, Guid.Empty,
            ActividadFinanciera.PasivoTransferencia, RolContableAhorro.Control, 75m, fecha);
        Exitoso(transfer, "depósito por transferencia entre cuentas");
        var asiento = await AsientoAsync(mundo, transfer.Valor!.Value);
        Assert.True(asiento.EstaBalanceado);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == "2.5.90.90.10" && p.Debe == 75m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == "2.1.01.35.05" && p.Haber == 75m);

        // Corregir la cuenta de la actividad.
        Exitoso(await Send(mundo, new ActualizarMapeoActividadFinanciera(transferencia.Valor, "2.5.90.90.20", usuario)), "actualizar actividad");
        await Rejected(mundo.Boot, () => Send(mundo, new ActualizarMapeoActividadFinanciera(
            transferencia.Valor, "1.1.01.05.05", usuario)), "admite");
        var corregida = await ContabilizarAsync(mundo, sucursalId, producto.Valor, Guid.Empty,
            ActividadFinanciera.PasivoTransferencia, RolContableAhorro.Control, 5m, fecha);
        Exitoso(corregida, "transferencia tras corregir la actividad");
        Assert.Contains((await AsientoAsync(mundo, corregida.Valor!.Value)).Partidas,
            p => p.CuentaCodigo == "2.5.90.90.20" && p.Debe == 5m);

        // Eliminarla: las operaciones que la necesitan se rechazan sin dejar nada.
        Exitoso(await Send(mundo, new EliminarMapeoActividadFinanciera(transferencia.Valor, usuario)), "eliminar actividad");
        Assert.DoesNotContain((await Send(mundo, new ListarMapeosActividadFinanciera())).Valor,
            a => a.Actividad == "PasivoTransferencia");
        await Rejected(mundo.Boot, () => ContabilizarAsync(mundo, sucursalId, producto.Valor, Guid.Empty,
            ActividadFinanciera.PasivoTransferencia, RolContableAhorro.Control, 5m, fecha), "No hay cuenta para la actividad financiera");
        await Rejected(mundo.Boot, () => Send(mundo, new EliminarMapeoActividadFinanciera(transferencia.Valor, usuario)), "no encontrado");

        // Se puede volver a configurar.
        Exitoso(await Send(mundo, new CrearMapeoActividadFinanciera(
            ActividadFinanciera.PasivoTransferencia, "2.5.90.90.10", usuario)), "reconfigurar actividad");

        // El índice único por actividad existe en la base real.
        await Assert.ThrowsAsync<DbUpdateException>(() => Db(mundo, async db =>
        {
            db.MapeosActividadFinanciera.Add(MapeoActividadFinanciera.Crear(ActividadFinanciera.EfectivoVentanilla, "1.1.01.05.10"));
            return await db.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task Journey_CierreContable_NoAdmiteFechaFuturaYSePuedeDeshacerElUltimo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cierre");
        var usuario = mundo.Usuario;
        var sucursalId = await SucursalAsync(mundo);
        await AsegurarPeriodoAsync(mundo, 2026, 10);

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Cierre", "Vista", 2.5m, usuario));
        Exitoso(producto, "CrearProductoAhorro");
        Exitoso(await Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", null, usuario)), "ReferenciaFondos");
        Exitoso(await Send(mundo, new CrearMapeoRolProducto(
            producto.Valor, RolContableAhorro.Control, "2.1.01.35.05", null, usuario)), "Control");

        Task<Resultado<int?>> Depositar(DateOnly fecha) => ContabilizarAsync(mundo, sucursalId, producto.Valor, Guid.Empty,
            RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control, 10m, fecha);

        // Fineract: un cierre con fecha futura no se admite (hoy de prueba: 2026-10-03).
        await Rejected(mundo.Boot, () => Send(mundo, new RegistrarCierreContable(
            sucursalId, new DateOnly(2026, 10, 4), usuario)), "futura");

        var primero = await Send(mundo, new RegistrarCierreContable(sucursalId, new DateOnly(2026, 10, 1), usuario, "E2E 1"));
        Exitoso(primero, "primer cierre");
        var ultimo = await Send(mundo, new RegistrarCierreContable(sucursalId, new DateOnly(2026, 10, 3), usuario, "E2E 2"));
        Exitoso(ultimo, "segundo cierre");

        // La consulta devuelve primero el más reciente, que es el único que se puede deshacer.
        var cierres = await Send(mundo, new ListarCierresContables(sucursalId));
        Exitoso(cierres, "ListarCierresContables");
        Guid[] enOrden = [ultimo.Valor, primero.Valor];
        Assert.Equal(enOrden, cierres.Valor.Select(c => c.Id));
        Assert.Equal(new DateOnly(2026, 10, 3), cierres.Valor[0].FechaCierre);
        Assert.Equal("E2E 2", cierres.Valor[0].Comentario);

        // La fecha de cierre queda bloqueada (inclusive) y también las anteriores.
        await Rejected(mundo.Boot, () => Depositar(new DateOnly(2026, 10, 3)), "cierre contable");
        await Rejected(mundo.Boot, () => Depositar(new DateOnly(2026, 10, 2)), "cierre contable");

        // Solo se deshace el último cierre de la agencia.
        await Rejected(mundo.Boot, () => Send(mundo, new EliminarCierreContable(primero.Valor, usuario)), "último cierre");
        Exitoso(await Send(mundo, new EliminarCierreContable(ultimo.Valor, usuario)), "eliminar el último cierre");
        Assert.Equal(primero.Valor, Assert.Single((await Send(mundo, new ListarCierresContables(sucursalId))).Valor).Id);
        Exitoso(await Depositar(new DateOnly(2026, 10, 3)), "depósito tras deshacer el último cierre");
        await Rejected(mundo.Boot, () => Depositar(new DateOnly(2026, 10, 1)), "cierre contable");

        Exitoso(await Send(mundo, new EliminarCierreContable(primero.Valor, usuario)), "eliminar el cierre restante");
        Exitoso(await Depositar(new DateOnly(2026, 10, 1)), "depósito sin cierres");

        // Quedó rastro de las bajas en la bitácora de auditoría.
        var bajas = await Db(mundo, db => db.AuditoriaComandos.CountAsync(a => a.Accion == "CierreContable.Eliminar"));
        Assert.Equal(2, bajas);
    }

    [Fact]
    public async Task Journey_ProductoAhorro_TipoDeContabilidadSoloCaja_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("tipo-contab");
        var usuario = mundo.Usuario;

        var porDefecto = await Send(mundo, new CrearProductoAhorro("E2E Contab Defecto", "Vista", 2m, usuario));
        var explicita = await Send(mundo, new CrearProductoAhorro("E2E Contab Caja", "Vista", 2m, usuario, TipoContabilidad: "caja"));
        Exitoso(porDefecto, "producto por defecto");
        Exitoso(explicita, "producto con Caja explícita");

        var productos = await Send(mundo, new ListarProductosAhorro());
        Exitoso(productos, "ListarProductosAhorro");
        Assert.Equal("Caja", productos.Valor.Single(p => p.Id == porDefecto.Valor).TipoContabilidad);
        Assert.Equal("Caja", productos.Valor.Single(p => p.Id == explicita.Valor).TipoContabilidad);

        // Un producto sin contabilidad dejaría dinero sin asiento; el devengo aún no existe; y un nombre ajeno no es un tipo.
        await Rejected(mundo.Boot, () => Send(mundo, new CrearProductoAhorro(
            "E2E Contab Ninguna", "Vista", 2m, usuario, TipoContabilidad: "Ninguna")), "sin contabilidad");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearProductoAhorro(
            "E2E Contab Devengo", "Vista", 2m, usuario, TipoContabilidad: "DevengoPeriodico")), "devengo");
        await Rejected(mundo.Boot, () => Send(mundo, new CrearProductoAhorro(
            "E2E Contab Inventado", "Vista", 2m, usuario, TipoContabilidad: "Inventado")), "no válido");

        // El valor llegó a la columna nueva de la base real.
        var guardado = await Db(mundo, db => db.ProductosAhorro.AsNoTracking()
            .Where(p => p.Id == explicita.Valor).Select(p => p.TipoContabilidad).SingleAsync());
        Assert.Equal(SICAFIN.Domain.Productos.TipoContabilidadAhorro.Caja, guardado);
    }
}
