using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Infrastructure.Reporting;

namespace SICAFIN.Tests.Infrastructure;

public sealed class ServicioReportesTests
{
    [Fact]
    public void TablaAmortizacionPdf_GeneraBytesValidos()
    {
        var credito = new CreditoDto(
            Guid.CreateVersion7(), "CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            1200m, 1200m, 12m, 3, "Activo", new DateOnly(2026, 1, 6), new DateOnly(2026, 1, 6),
            new DateOnly(2026, 1, 6), 1200m,
            [new CuotaDto(1, new DateOnly(2026, 2, 6), 394m, 12m, 406m, "Pendiente")],
            [], [], []);

        var servicio = new ServicioReportes();
        var pdf = servicio.TablaAmortizacionPdf(credito);

        Assert.NotNull(pdf);
        Assert.True(pdf.Length > 500);
    }
}
