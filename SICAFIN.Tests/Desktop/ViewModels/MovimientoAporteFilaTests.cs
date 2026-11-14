using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class MovimientoAporteFilaTests
{
    [Theory]
    [InlineData("Compra", true, "Compra de certificados")]
    [InlineData("Devolucion", true, "Devolución de aportes")]
    [InlineData("Dividendo", false, "Excedente declarado")]
    [InlineData("PagoDividendo", false, "Pago de excedente")]
    public void DineroDelDividendo_NoSePresentaComoCertificado(string type, bool certificate, string title)
    {
        var utc = new DateTime(2026, 11, 14, 2, 0, 0, DateTimeKind.Utc);
        var dto = new MovimientoAporteDto(type, 1, 17.53m, 17.53m, DateTime.SpecifyKind(utc, DateTimeKind.Unspecified),
            "diego.cedeno", null, null, new(2026, 10, 26), 2025);
        var row = new MovimientoAporteFila(dto);
        Assert.Equal(title, row.TipoTexto);
        Assert.Equal(17.53m, row.Total);
        Assert.Equal(certificate ? "1" : "—", row.CantidadTexto);
        if (!certificate) Assert.Equal("—", row.ValorUnitarioTexto);
        Assert.Equal(utc, row.Fecha.ToUniversalTime());
        Assert.Equal(new DateOnly(2026, 10, 26), row.FechaValor);
        Assert.Same(dto, row.Movimiento);
    }
}
