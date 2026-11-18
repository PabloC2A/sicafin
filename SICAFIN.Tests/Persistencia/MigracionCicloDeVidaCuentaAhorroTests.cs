using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Una base con cuentas activas y cerradas sobrevive a la migración del ciclo de vida: cada cuenta existente aparece
/// como solicitada, aprobada y activada el día de su apertura por quien la creó, la cerrada toma como cierre el día de su
/// último movimiento, y el Administrador y el Gerente reciben el permiso de aprobar sin duplicarlo.
/// </summary>
public sealed class MigracionCicloDeVidaCuentaAhorroTests
{
    private const string EsquemaAnterior = "20261011134300_ProductoAhorroConTerminosYNombreCorto";

    private static readonly Guid Producto = Guid.Parse("00000000-0000-0000-0000-0000000000AA");
    private static readonly Guid CuentaActiva = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid CuentaCerrada = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid CuentaCerradaSinMovimientos = Guid.Parse("00000000-0000-0000-0000-000000000003");

    [Fact]
    public async Task LasCuentasExistentes_SeVenSolicitadasAprobadasYActivadasElDiaDeSuApertura()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("FechaSolicitud", await BaseMigrableTemporal.ColumnasAsync(antes, "CuentasAhorro"));
                await InsertarDatosAsync(antes);
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            var activa = await despues.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == CuentaActiva);
            Assert.Equal(EstadoCuentaAhorro.Activa, activa.Estado);
            Assert.Equal(new DateOnly(2026, 2, 3), activa.FechaSolicitud);
            Assert.Equal(new DateOnly(2026, 2, 3), activa.FechaAprobacion);
            Assert.Equal(new DateOnly(2026, 2, 3), activa.FechaApertura);
            Assert.Equal("cajero1", activa.AprobadaPor);
            Assert.Equal("cajero1", activa.ActivadaPor);
            Assert.Null(activa.FechaCierre);
            Assert.Null(activa.BloqueadaHasta);
            Assert.Empty(await despues.Database.GetPendingMigrationsAsync());
        });
    }

    [Fact]
    public async Task LaCuentaCerrada_TomaComoCierreElDiaDeSuUltimoMovimiento()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                await InsertarDatosAsync(antes);
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            var cerrada = await despues.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == CuentaCerrada);
            Assert.Equal(EstadoCuentaAhorro.Cerrada, cerrada.Estado);
            Assert.Equal(new DateOnly(2026, 2, 20), cerrada.FechaCierre);
            Assert.Equal("cajero2", cerrada.CerradaPor);
            Assert.Null(cerrada.MotivoCierre);

            // Sin movimientos, la única fecha que queda es la de apertura.
            var vacia = await despues.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == CuentaCerradaSinMovimientos);
            Assert.Equal(new DateOnly(2026, 1, 10), vacia.FechaCierre);
            Assert.Equal("cajero1", vacia.CerradaPor);
        });
    }

    [Fact]
    public async Task ElPermisoDeAprobar_LoRecibenAdministradorYGerenteUnaSolaVez()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                await InsertarDatosAsync(antes);
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            var roles = await despues.Roles.AsNoTracking().ToDictionaryAsync(r => r.Nombre);
            Assert.Contains("ahorros.aprobar", roles["Administrador"].Permisos);
            Assert.Contains("ahorros.aprobar", roles["Gerente"].Permisos);
            Assert.DoesNotContain("ahorros.aprobar", roles["Cajero"].Permisos);
            Assert.Single(roles["Gerente"].Permisos, p => p == "ahorros.aprobar");
            Assert.Contains("clientes.crear", roles["Administrador"].Permisos);
        });
    }

    [Fact]
    public async Task MigrarHaciaAtras_QuitaLasColumnasSinPerderLasCuentas()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            await InsertarDatosAsync(contexto);
            await contexto.Database.MigrateAsync();

            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);

            var columnas = await BaseMigrableTemporal.ColumnasAsync(contexto, "CuentasAhorro");
            Assert.DoesNotContain("FechaSolicitud", columnas);
            Assert.DoesNotContain("BloqueadaHasta", columnas);
            Assert.Equal(3, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM CuentasAhorro").SingleAsync());
            var rolesDown = await contexto.Roles.AsNoTracking().ToDictionaryAsync(r => r.Nombre);
            Assert.DoesNotContain("ahorros.aprobar", rolesDown["Administrador"].Permisos);
            Assert.DoesNotContain("ahorros.aprobar", rolesDown["Gerente"].Permisos);

            await contexto.Database.MigrateAsync();
            Assert.Equal(3, await contexto.CuentasAhorro.AsNoTracking().CountAsync());
            contexto.ChangeTracker.Clear();
            var rolesUp = await contexto.Roles.AsNoTracking().ToDictionaryAsync(r => r.Nombre);
            Assert.Contains("ahorros.aprobar", rolesUp["Administrador"].Permisos);
            Assert.Contains("ahorros.aprobar", rolesUp["Gerente"].Permisos);
        });
    }

    private static async Task InsertarDatosAsync(SicafinDbContext contexto)
    {
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO ProductosAhorro (Id, Activo, CreadoEn, Nombre, NombreCorto, SaldoMinimoApertura, " +
            "TasaInteresAnual, Tipo) VALUES ({0}, 1, '2026-01-01 00:00:00', 'Vista', 'VIST', '0', '2.500', 'Vista')",
            Texto(Producto));

        await InsertarCuentaAsync(contexto, CuentaActiva, "AHO-01-000001", "Activa", "2026-02-03", "cajero1", null);
        await InsertarCuentaAsync(contexto, CuentaCerrada, "AHO-01-000002", "Cerrada", "2026-02-01", "cajero1", "cajero2");
        await InsertarCuentaAsync(
            contexto, CuentaCerradaSinMovimientos, "AHO-01-000003", "Cerrada", "2026-01-10", "cajero1", null);

        await InsertarMovimientoAsync(contexto, CuentaCerrada, "Deposito", "2026-02-01", "2026-02-01 09:00:00");
        await InsertarMovimientoAsync(contexto, CuentaCerrada, "Retiro", "2026-02-20", "2026-02-20 15:30:00");
        await InsertarMovimientoAsync(contexto, CuentaActiva, "Deposito", "2026-02-03", "2026-02-03 10:00:00");

        await InsertarRolAsync(contexto, "Administrador", ["clientes.crear", "ahorros.operar"]);
        await InsertarRolAsync(contexto, "Gerente", ["clientes.crear", "ahorros.operar", "ahorros.aprobar"]);
        await InsertarRolAsync(contexto, "Cajero", ["ahorros.operar"]);
    }

    private static Task<int> InsertarCuentaAsync(
        SicafinDbContext contexto, Guid id, string numero, string estado, string apertura, string creadoPor,
        string? modificadoPor) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO CuentasAhorro (Id, ClienteId, CreadoEn, CreadoPor, ModificadoEn, ModificadoPor, Estado, " +
            "FechaApertura, FechaUltimoInteres, NumeroCuenta, ProductoAhorroId, Saldo, SucursalId, TasaPactada) " +
            "VALUES ({0}, {1}, '2026-01-02 00:00:00', {2}, '2026-03-30 00:00:00', {3}, {4}, {5}, {5}, {6}, {7}, '0', " +
            "{8}, '2.500')",
            Texto(id), Texto(Guid.CreateVersion7()), creadoPor, modificadoPor!, estado, apertura, numero,
            Texto(Producto), Texto(Guid.CreateVersion7()));

    private static Task<int> InsertarMovimientoAsync(
        SicafinDbContext contexto, Guid cuenta, string tipo, string fechaValor, string fecha) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO MovimientoAhorro (Id, CuentaId, Fecha, FechaValor, Monto, Tipo, UsuarioId) " +
            "VALUES ({0}, {1}, {2}, {3}, '10.00', {4}, 'cajero1')",
            Texto(Guid.CreateVersion7()), Texto(cuenta), fecha, fechaValor, tipo);

    private static Task<int> InsertarRolAsync(SicafinDbContext contexto, string nombre, string[] permisos) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO Roles (Id, Activo, CreadoEn, Nombre, Permisos) VALUES ({0}, 1, '2026-01-01 00:00:00', {1}, {2})",
            Texto(Guid.CreateVersion7()), nombre,
            "[" + string.Join(",", permisos.Select(p => $"\"{p}\"")) + "]");

    private static string Texto(Guid id) => id.ToString().ToUpperInvariant();
}
