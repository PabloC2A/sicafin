using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Seguridad;
using System.Reflection;

namespace SICAFIN.Tests.Domain;

/// <summary>Los movimientos sin fecha valor explícita toman la fecha local, no la UTC.</summary>
public sealed class FechaValorPorDefectoTests
{

    private static readonly Guid MedioId = Guid.CreateVersion7();

    [Fact]
    public void Movimientos_FechaValorPorDefecto_UsaFechaLocalNoUtc()
    {
        var localHoy = DateOnly.FromDateTime(DateTime.Now);

        var movCaja = new MovimientoCaja(TipoMovimientoCaja.Entrada, 10m, "cajero");
        Assert.Equal(localHoy, movCaja.FechaValor);

        var movAporte = new MovimientoAporte(TipoMovimientoAporte.Compra, 1, 10m, "cajero");
        Assert.Equal(localHoy, movAporte.FechaValor);

        var abonoCargo = new AbonoCargo(TipoAbonoCargo.Pago, 5m, MedioId, "cajero");
        Assert.Equal(localHoy, abonoCargo.FechaValor);
    }
}
