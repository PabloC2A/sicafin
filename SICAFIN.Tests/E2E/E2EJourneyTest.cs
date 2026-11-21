using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Tests.Soporte;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Personal;
using System.Text.Json;

namespace SICAFIN.Tests.E2E;

/// <summary>
/// Recursos por caso (xUnit libera incluso cuando falla el login o una aserción) y el arranque común de las jornadas:
/// fecha operativa fija, base nueva y cifrada por caso, sesión del administrador y los asistentes para enviar
/// comandos, leer la base y exigir éxito. Antes cada archivo E2EJourneys* copiaba todo esto.
/// </summary>
public abstract class E2EJourneyTest : IDisposable
{
    /// <summary>Clave del administrador sembrado en las bases de las jornadas.</summary>
    protected const string ClaveAdmin = "E2E-admin-local-2026";

    /// <summary>
    /// Fecha operativa de cada caso. Arranca el 3 de octubre de 2026 y el caso la mueve con <see cref="FijarFecha"/> para
    /// operar en otros días (el interés necesita días pasados con saldo): el libro no admite cambiar lo ya confirmado, así
    /// que la historia se construye operando, no editando la base.
    /// </summary>
    protected sealed class RelojPrueba : IFechaOperativa
    {
        public DateOnly Hoy { get; set; } = new(2026, 10, 3);
        public DateTime Ahora => Hoy.ToDateTime(new TimeOnly(12, 0));
    }

    /// <summary>La aplicación arrancada para un caso y la sesión del usuario que opera.</summary>
    protected class Mundo(BootstrapResult boot)
    {
        public BootstrapResult Boot { get; } = boot;
        public SesionDto Sesion { get; set; } = null!;
        public string Usuario => Sesion.Codigo;
    }

    private readonly List<(BootstrapResult Boot, string Directory, string Connection)> resources = [];

    /// <summary>
    /// Arranca la aplicación sobre una base nueva y cifrada con la fecha operativa fija. La carpeta del caso es única dentro
    /// de la corrida (<see cref="CarpetasPrueba"/>) y guarda la base y sus logs. La clave lleva el número de la jornada
    /// (E2EJourneys26Tests → e2e26) para que cada archivo tenga la suya.
    /// </summary>
    protected BootstrapResult Arrancar(string nombre)
    {
        var jornada = GetType().Name.Replace("Journeys", "").Replace("Tests", "");   // p. ej. E2E26
        var dir = CarpetasPrueba.NuevoCaso($"e2e-{jornada.ToLowerInvariant()}-{nombre}");
        var reloj = new RelojPrueba();
        var boot = Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"{jornada}-{nombre}-local",
            claveAdminOverride: ClaveAdmin,
            rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa>(reloj));
        using (var ambito = boot.Services.CreateScope())
            PlanContablePrueba.Aplicar(ambito.ServiceProvider.GetRequiredService<SicafinDbContext>());
        return Own(boot, dir);
    }

    /// <summary>Arranca la aplicación e inicia sesión como el administrador sembrado, por la pantalla de ingreso.</summary>
    protected async Task<Mundo> MundoLogueadoAsync(string nombre) =>
        await IniciarSesionAsync(new Mundo(Arrancar(nombre)));

    /// <summary>
    /// Inicia sesión como el administrador sembrado, por la pantalla de ingreso, y deja la sesión en el mundo. Una
    /// jornada con otra fecha operativa o un mundo propio arranca a su manera y reutiliza este paso.
    /// </summary>
    protected static async Task<TMundo> IniciarSesionAsync<TMundo>(TMundo mundo) where TMundo : Mundo
    {
        using var login = mundo.Boot.Services.CreateScope();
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

    /// <summary>
    /// Envía un comando por el pipeline real, con la sesión del mundo (o la indicada en <paramref name="como"/>). Cada
    /// producto de ahorro que la jornada crea recibe sus roles de prueba: la configuración que haría el contador.
    /// </summary>
    protected static async Task<Resultado<T>> Send<T>(Mundo mundo, IRequest<Resultado<T>> comando, SesionDto? como = null)
    {
        var resultado = await Enviar(mundo, comando, como);
        if (comando is SICAFIN.Application.Productos.Comandos.CrearProductoAhorro
            && resultado is Resultado<Guid> creado && creado.EsExitoso)
            await ConfigurarRolesDePruebaAsync(mundo, creado.Valor);
        if (comando is SICAFIN.Application.Productos.Comandos.CrearProductoCredito
            && resultado is Resultado<Guid> creadoCredito && creadoCredito.EsExitoso)
            await ConfigurarRolesDeCreditoDePruebaAsync(mundo, creadoCredito.Valor);
        if (comando is SICAFIN.Application.Productos.Comandos.CrearProductoAporte
            && resultado is Resultado<Guid> creadoAporte && creadoAporte.EsExitoso)
            await ConfigurarRolesDeAporteDePruebaAsync(mundo, creadoAporte.Valor);
        return resultado;
    }

    protected static async Task<Resultado<T>> Enviar<T>(Mundo mundo, IRequest<Resultado<T>> comando, SesionDto? como = null)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(como ?? mundo.Sesion);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(comando);
    }

    /// <summary>
    /// Asigna a un producto de ahorro los roles del plan de prueba. Sin roles el producto no opera, así que una jornada
    /// lo configura antes de usarlo; la pantalla que los configura aún no existe.
    /// </summary>
    private static async Task ConfigurarRolesDePruebaAsync(Mundo mundo, Guid productoId)
    {
        foreach (var (rol, cuenta) in PlanContablePrueba.RolesAhorro)
        {
            var asignado = await Enviar(mundo,
                new SICAFIN.Application.Contabilidad.Comandos.CrearMapeoRolProducto(productoId, rol, cuenta, null, mundo.Usuario), null);
            Exitoso(asignado, $"rol {rol}");
        }

        Exitoso(await Enviar(mundo,
            new SICAFIN.Application.Productos.Comandos.HabilitarProductoAhorro(productoId, mundo.Usuario)),
            "habilitar el producto");
    }

    /// <summary>
    /// Asigna a un producto de aporte los roles del plan de prueba y lo habilita. Sin roles el producto no opera.
    /// </summary>
    private static async Task ConfigurarRolesDeAporteDePruebaAsync(Mundo mundo, Guid productoId)
    {
        foreach (var (rol, cuenta) in PlanContablePrueba.RolesAporte)
        {
            var asignado = await Enviar(mundo,
                new SICAFIN.Application.Contabilidad.Comandos.CrearMapeoRolAporte(productoId, rol, cuenta, null, mundo.Usuario), null);
            Exitoso(asignado, $"rol de aporte {rol}");
        }

        Exitoso(await Enviar(mundo,
            new SICAFIN.Application.Productos.Comandos.HabilitarProductoAporte(productoId, mundo.Usuario)),
            "habilitar el producto de aporte");
    }

    /// <summary>
    /// Asigna a un producto de crédito los roles del plan de prueba y lo habilita. Sin roles el producto no opera.
    /// </summary>
    private static async Task ConfigurarRolesDeCreditoDePruebaAsync(Mundo mundo, Guid productoId)
    {
        foreach (var (rol, cuenta) in PlanContablePrueba.RolesCredito)
        {
            var asignado = await Enviar(mundo,
                new SICAFIN.Application.Contabilidad.Comandos.CrearMapeoRolCredito(productoId, rol, cuenta, null, mundo.Usuario), null);
            Exitoso(asignado, $"rol de crédito {rol}");
        }

        Exitoso(await Enviar(mundo,
            new SICAFIN.Application.Productos.Comandos.HabilitarProductoCredito(productoId, mundo.Usuario)),
            "habilitar el producto de crédito");
    }

    /// <summary>Ejecuta una lectura o escritura directa sobre la base del mundo, en su propio ámbito.</summary>
    protected static async Task<T> Db<T>(Mundo mundo, Func<SicafinDbContext, Task<T>> leer)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        return await leer(scope.ServiceProvider.GetRequiredService<SicafinDbContext>());
    }

    /// <summary>
    /// Mueve la fecha operativa del caso (las operaciones se fechan en ella) y asegura el período contable de ese mes.
    /// </summary>
    protected static void FijarFecha(Mundo mundo, DateOnly fecha)
    {
        ((RelojPrueba)mundo.Boot.Services.GetRequiredService<IFechaOperativa>()).Hoy = fecha;
        using var scope = mundo.Boot.Services.CreateScope();
        AsegurarPeriodoDeLaFechaOperativa(scope.ServiceProvider);
    }

    protected static void Exitoso<T>(Resultado<T> r, string paso) =>
        Assert.True(r.EsExitoso, $"{paso}: " + string.Join(" | ", r.Errores.Select(e => e.Mensaje)));

    /// <summary>Registra y aprueba un socio con la cédula indicada (las cédulas no se repiten dentro de una base).</summary>
    protected static async Task<Guid> SocioActivoAsync(Mundo mundo, string cedula)
    {
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(cedula, "Cedula", "E2E", "Journey", sucursalId, mundo.Usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, mundo.Usuario)), "AprobarCliente");
        return socio.Valor;
    }

    /// <summary>Crea una caja y un cajero y abre un turno con el fondo indicado; devuelve el id del turno.</summary>
    protected static async Task<Guid> TurnoAbiertoAsync(Mundo mundo, decimal fondo = 50000m)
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
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, fondo, mundo.Usuario));
        Exitoso(turno, "AbrirTurno");
        return turno.Valor;
    }

    protected BootstrapResult Own(BootstrapResult boot, string directory)
    {
        using var scope = boot.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<SicafinDbContext>().Database.GetConnectionString()!;
        resources.Add((boot, directory, connection));
        AsegurarPeriodoDeLaFechaOperativa(scope.ServiceProvider);
        return boot;
    }

    /// <summary>
    /// El arranque asegura el período del mes REAL del reloj, pero cada jornada fija su propia fecha operativa. Con la
    /// contabilización estricta (sin período no hay asiento), una jornada con fecha de otro mes fallaría apenas el
    /// reloj cambiara de mes: se asegura el período de la fecha operativa de la jornada.
    /// </summary>
    private static void AsegurarPeriodoDeLaFechaOperativa(IServiceProvider servicios)
    {
        var hoy = servicios.GetRequiredService<IFechaOperativa>().Hoy;
        var db = servicios.GetRequiredService<SicafinDbContext>();
        if (db.PeriodosContables.Any(p => p.Anio == hoy.Year && p.Mes == hoy.Month))
            return;

        db.PeriodosContables.Add(PeriodoContable.Crear(hoy.Year, hoy.Month));
        db.SaveChanges();
    }

    protected static async Task<Resultado<T>> Rejected<T>(BootstrapResult boot,
        Func<Task<Resultado<T>>> operation, string expectedError, params string[] allowedChanges)
    {
        string[] excluded = ["AuditoriaComandos", .. allowedChanges];
        var before = await Snapshot(boot, excluded);
        var result = await operation();
        Assert.False(result.EsExitoso);
        Assert.Contains(result.Errores, e => e.Mensaje.Contains(expectedError, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(before, await Snapshot(boot, excluded));
        return result;
    }

    protected static async Task<string[]> Snapshot(BootstrapResult boot, params string[] excluded)
    {
        using var scope = boot.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
        return await Snapshot((SqliteConnection)db.Database.GetDbConnection(), excluded);
    }

    protected static async Task<string[]> Snapshot(SqliteConnection connection, params string[] excluded)
    {
        var close = connection.State != System.Data.ConnectionState.Open;
        if (close) await connection.OpenAsync();
        try
        {
            var tables = new List<string>();
            using (var command = connection.CreateCommand())
            {
                // El índice FTS sin contenido no admite SELECT *. Sus tablas de respaldo, que sí
                // forman parte del estado persistido que comparamos, siguen incluidas.
                command.CommandText = """
                    SELECT name FROM pragma_table_list
                    WHERE schema = 'main' AND type IN ('table', 'shadow') AND name NOT LIKE 'sqlite_%'
                    ORDER BY name
                    """;
                using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync()) tables.Add(reader.GetString(0));
            }
            var rows = new List<string>();
            foreach (var table in tables.Where(t => !excluded.Contains(t)))
            {
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT * FROM \"" + table.Replace("\"", "\"\"") + "\"";
                using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var values = new object[reader.FieldCount];
                    reader.GetValues(values);
                    rows.Add(table + ":" + JsonSerializer.Serialize(values.Select(v => v is DBNull ? null : v)));
                }
            }
            return rows.Order(StringComparer.Ordinal).ToArray();
        }
        finally { if (close) await connection.CloseAsync(); }
    }

    public void Dispose()
    {
        foreach (var resource in resources.AsEnumerable().Reverse())
        {
            try { resource.Boot.Dispose(); }
            finally
            {
                using var connection = new SqliteConnection(resource.Connection);
                SqliteConnection.ClearPool(connection);
                var full = Path.GetFullPath(resource.Directory);
                var raiz = Path.GetFullPath(CarpetasPrueba.Raiz);
                Assert.StartsWith(raiz, full, StringComparison.OrdinalIgnoreCase);
                CarpetasPrueba.Liberar(full);
            }
        }
        GC.SuppressFinalize(this);
    }
}
