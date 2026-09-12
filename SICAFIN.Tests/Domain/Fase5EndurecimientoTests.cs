using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Domain;

public sealed class Fase5EndurecimientoTests
{
    [Fact]
    public void AsientoPublicado_EsInmutable_EnDominio()
    {
        var a = AsientoContable.Crear(1, TipoAsiento.Diario, new DateOnly(2026, 3, 1), "Prueba");
        a.AgregarPartida("1.1.01.05.05", 10m, 0);
        a.AgregarPartida("2.1.01.35.05", 0, 10m);
        a.Publicar();
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            a.AgregarPartida("1.1.01.05.05", 1m, 0));
    }

    [Fact]
    public void TablaAmortizacionPdf_GeneraBytes()
    {
        var credito = new CreditoDto(
            Guid.CreateVersion7(), "CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            1200m, 1200m, 12m, 3, "Activo", new DateOnly(2026, 1, 6), new DateOnly(2026, 1, 6),
            new DateOnly(2026, 1, 6), 1200m,
            [new CuotaDto(1, new DateOnly(2026, 2, 6), 394m, 12m, 406m, "Pendiente")],
            [], [], []);
        var pdf = new SICAFIN.Infrastructure.Reporting.ServicioReportes().TablaAmortizacionPdf(credito);
        Assert.True(pdf.Length > 500);
    }

    [Fact]
    public void Ahorro_CargoSinSaldo_Lanza()
    {
        var cuenta = SICAFIN.Domain.Ahorros.CuentaAhorro.Abrir("AHO-01-000009", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 5m, new DateOnly(2026, 1, 1));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cuenta.AplicarCargo(5m, "CAJERO1"));
    }
}
