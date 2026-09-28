using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Las reglas por estado viven en los DTO de Application (atadas a los enums del
/// dominio), no en strings repetidos por cada pantalla.
/// </summary>
public sealed class EstadosDtoTests
{
    private static CuotaDto Cuota(int numero, EstadoCuota estado) =>
        new(numero, new DateOnly(2026, 1, 1).AddMonths(numero), 100m, 10m, 110m + numero, estado.ToString());

    private static CreditoDto Credito(EstadoCredito estado, params CuotaDto[] cuotas) => new(
        Guid.NewGuid(), "CRE-01-000001", Guid.NewGuid(), Guid.NewGuid(),
        1000m, 1000m, 12m, 12, estado.ToString(),
        new DateOnly(2026, 1, 1), null, null, 1000m,
        cuotas, [], [], []);

    [Theory]
    [InlineData(EstadoCredito.Solicitado, true, false, false)]
    [InlineData(EstadoCredito.Aprobado, false, true, false)]
    [InlineData(EstadoCredito.Activo, false, false, true)]
    [InlineData(EstadoCredito.Pagado, false, false, false)]
    [InlineData(EstadoCredito.Rechazado, false, false, false)]
    public void Credito_FlagsSegunEstado(EstadoCredito estado, bool aprobar, bool desembolsar, bool operar)
    {
        var credito = Credito(estado);

        Assert.Equal(aprobar, credito.PuedeAprobarse);
        Assert.Equal(desembolsar, credito.PuedeDesembolsarse);
        Assert.Equal(operar, credito.PuedeCobrarse);
        Assert.Equal(operar, credito.PuedeReestructurarse);
    }

    [Fact]
    public void Credito_ProximaCuota_EsLaPendienteDeMenorNumero()
    {
        var credito = Credito(EstadoCredito.Activo,
            Cuota(3, EstadoCuota.Pendiente), Cuota(1, EstadoCuota.Pagada), Cuota(2, EstadoCuota.Pendiente));

        Assert.Equal(2, credito.ProximaCuota?.Numero);
    }

    [Fact]
    public void Credito_SinCuotasPendientes_ProximaCuotaNull()
    {
        Assert.Null(Credito(EstadoCredito.Pagado, Cuota(1, EstadoCuota.Pagada)).ProximaCuota);
    }

    [Theory]
    [InlineData(EstadoCuentaAhorro.Activa, "2026-09-15", true)]
    [InlineData(EstadoCuentaAhorro.Activa, "2026-09-14", true)]
    [InlineData(EstadoCuentaAhorro.Activa, "2026-09-16", false)]
    [InlineData(EstadoCuentaAhorro.Cerrada, "2026-09-01", false)]
    public void Dpf_PuedeLiquidarseSoloActivoYVencidoALaFechaOperativa(
        EstadoCuentaAhorro estado, string vencimiento, bool esperado)
    {
        var cuenta = new CuentaAhorroDto(
            Guid.NewGuid(), "AHO-01-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            5m, 1000m, estado.ToString(), new DateOnly(2026, 6, 15), new DateOnly(2026, 6, 15),
            90, DateOnly.Parse(vencimiento, System.Globalization.CultureInfo.InvariantCulture), []);

        Assert.Equal(esperado, cuenta.PuedeLiquidarseEl(new DateOnly(2026, 9, 15)));
    }

    [Fact]
    public void Ahorro_SinVencimiento_NoEsLiquidable()
    {
        var cuenta = new CuentaAhorroDto(
            Guid.NewGuid(), "AHO-01-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            1m, 10m, nameof(EstadoCuentaAhorro.Activa), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1),
            null, null, []);

        Assert.True(cuenta.EstaActiva);
        Assert.False(cuenta.PuedeLiquidarseEl(new DateOnly(2030, 1, 1)));
    }

    [Theory]
    [InlineData("Pendiente", 5, true, true)]
    [InlineData("Pendiente", 0, true, false)]
    [InlineData("Pagado", 0, false, false)]
    [InlineData("Anulado", 5, false, false)]
    public void Cargo_AdmiteAbonosSoloPendienteConSaldo(string estado, decimal saldo, bool pendiente, bool abonos)
    {
        var cargo = new CargoClienteDto(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Inscripción", 5m, false, null,
            5m - saldo, 0m, saldo, estado, []);

        Assert.Equal(pendiente, cargo.EstaPendiente);
        Assert.Equal(abonos, cargo.AdmiteAbonos);
    }
}
