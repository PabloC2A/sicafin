using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// El libro de movimientos llega a una base con historia: cada renglón que ya existía recupera el saldo corriente que dejó,
/// en el orden en que se registró y sumando en centavos, y el último renglón de la cuenta iguala su saldo. Ninguno de los
/// renglones anteriores tuvo sobregiro.
/// </summary>
public sealed class MigracionLibroMovimientosAhorroTests
{
    private const string EsquemaAnterior = "20261011134300_ProductoAhorroConTerminosYNombreCorto";

    private static readonly Guid Producto = Guid.Parse("00000000-0000-0000-0000-0000000000BB");
    private static readonly Guid CuentaConHistoria = Guid.Parse("00000000-0000-0000-0000-0000000000C1");
    private static readonly Guid CuentaDeCentavos = Guid.Parse("00000000-0000-0000-0000-0000000000C2");
    private static readonly string[] SaldosDeLaHistoria = ["100.00", "150.25", "120.15", "121.25", "119.25"];
    private static readonly string[] SaldosDeLosCentavos = ["0.10", "0.30", "0.00"];

    [Fact]
    public async Task RenglonesExistentes_RecuperanSuSaldoCorrienteEnOrdenDeRegistro()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                await InsertarProductoAsync(antes);
                await InsertarCuentaAsync(antes, CuentaConHistoria, "AHO-01-000001", "119.25");

                // Dos renglones con el mismo instante: el orden de registro (rowid) decide cuál va primero.
                await InsertarRenglonAsync(antes, CuentaConHistoria, "Deposito", "100.00", "2026-02-03 09:00:00");
                await InsertarRenglonAsync(antes, CuentaConHistoria, "Deposito", "50.25", "2026-02-04 09:00:00");
                await InsertarRenglonAsync(antes, CuentaConHistoria, "Retiro", "30.10", "2026-02-05 10:00:00");
                await InsertarRenglonAsync(antes, CuentaConHistoria, "Interes", "1.10", "2026-02-05 10:00:00");
                await InsertarRenglonAsync(antes, CuentaConHistoria, "Cargo", "2.00", "2026-02-06 08:00:00");
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            Assert.Equal(
                SaldosDeLaHistoria,
                await SaldosPosterioresAsync(despues, CuentaConHistoria));

            var cuenta = await despues.CuentasAhorro.AsNoTracking().Include(c => c.Movimientos)
                .SingleAsync(c => c.Id == CuentaConHistoria);
            Assert.Equal(119.25m, cuenta.Saldo);
            Assert.All(cuenta.Movimientos, m => Assert.Equal(0m, m.MontoSobregiro));
            Assert.All(cuenta.Movimientos, m => Assert.Null(m.OperacionId));
        });
    }

    [Fact]
    public async Task LaSuma_SeHaceEnCentavosYNoAcumulaErrorDeRedondeo()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                await InsertarProductoAsync(antes);
                await InsertarCuentaAsync(antes, CuentaDeCentavos, "AHO-01-000002", "0.00");
                await InsertarRenglonAsync(antes, CuentaDeCentavos, "Deposito", "0.10", "2026-03-01 09:00:00");
                await InsertarRenglonAsync(antes, CuentaDeCentavos, "Deposito", "0.20", "2026-03-02 09:00:00");
                await InsertarRenglonAsync(antes, CuentaDeCentavos, "Retiro", "0.30", "2026-03-03 09:00:00");
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            // En binario de punto flotante 0,10 + 0,20 no es exactamente 0,30; en centavos enteros sí cuadra a cero.
            Assert.Equal(SaldosDeLosCentavos, await SaldosPosterioresAsync(despues, CuentaDeCentavos));

            await despues.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            var colsDown = await BaseMigrableTemporal.ColumnasAsync(despues, "MovimientoAhorro");
            Assert.DoesNotContain("SaldoPosterior", colsDown);
            Assert.DoesNotContain("MontoSobregiro", colsDown);
            Assert.DoesNotContain("OperacionId", colsDown);
            await despues.Database.MigrateAsync();
        });
    }

    private static async Task<List<string>> SaldosPosterioresAsync(SicafinDbContext contexto, Guid cuenta) =>
        await contexto.Database.SqlQueryRaw<string>(
            "SELECT SaldoPosterior AS Value FROM MovimientoAhorro WHERE CuentaId = {0} ORDER BY Fecha, rowid",
            Texto(cuenta)).ToListAsync();

    private static async Task InsertarProductoAsync(SicafinDbContext contexto) =>
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO ProductosAhorro (Id, Activo, CreadoEn, Nombre, NombreCorto, SaldoMinimoApertura, " +
            "TasaInteresAnual, Tipo) VALUES ({0}, 1, '2026-01-01 00:00:00', 'Vista', 'VIST', '0', '2.500', 'Vista')",
            Texto(Producto));

    private static Task<int> InsertarCuentaAsync(SicafinDbContext contexto, Guid id, string numero, string saldo) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO CuentasAhorro (Id, ClienteId, CreadoEn, CreadoPor, ModificadoEn, ModificadoPor, Estado, " +
            "FechaApertura, FechaUltimoInteres, NumeroCuenta, ProductoAhorroId, Saldo, SucursalId, TasaPactada) " +
            "VALUES ({0}, {1}, '2026-01-02 00:00:00', 'cajero1', '2026-03-30 00:00:00', 'cajero1', 'Activa', " +
            "'2026-02-03', '2026-02-03', {2}, {3}, {4}, {5}, '2.500')",
            Texto(id), Texto(Guid.CreateVersion7()), numero, Texto(Producto), saldo, Texto(Guid.CreateVersion7()));

    private static Task<int> InsertarRenglonAsync(
        SicafinDbContext contexto, Guid cuenta, string tipo, string monto, string fecha) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO MovimientoAhorro (Id, CuentaId, Fecha, FechaValor, Monto, Tipo, UsuarioId) " +
            "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, 'cajero1')",
            Texto(Guid.CreateVersion7()), Texto(cuenta), fecha, fecha[..10], monto, tipo);

    private static string Texto(Guid id) => id.ToString().ToUpperInvariant();
}
