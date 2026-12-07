using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-84")]
public sealed class FormularioLicitudPruebas
{
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);
    private static readonly DateTimeOffset FirmadoUtc = new(2026, 11, 26, 15, 30, 0, TimeSpan.Zero);

    private static DatosFormularioLicitud DatosValidos(string? forma = "EFECTIVO", Guid? archivoId = null) => new(
        "  María Pérez  ",
        "  Venta de cosecha de cacao  ",
        "  Depósito en cuenta de ahorros  ",
        forma,
        archivoId);

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-4")]
    public void Crear_DatosValidos_NormalizaCamposYCalculaPeriodo()
    {
        var licitudId = Guid.CreateVersion7();
        var transaccionId = Guid.CreateVersion7();
        var contraparteId = Guid.CreateVersion7();

        var resultado = FormularioLicitud.Crear(
            licitudId,
            transaccionId,
            contraparteId,
            FechaOperativa,
            Dinero.DeDolares(5_000m),
            DatosValidos("efectivo"),
            FirmadoUtc);

        Assert.True(resultado.EsExito);
        Assert.Equal("2026-11", resultado.Valor.Periodo);
        Assert.Equal("María Pérez", resultado.Valor.BeneficiarioFinal);
        Assert.Equal("Venta de cosecha de cacao", resultado.Valor.OrigenFondos);
        Assert.Equal("Depósito en cuenta de ahorros", resultado.Valor.DestinoFondos);
        Assert.Equal(FormularioLicitud.FormaEfectivo, resultado.Valor.Forma);
        Assert.Equal(500_000L, resultado.Valor.EfectivoAcumuladoMes.Centavos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-4")]
    public void Crear_FormaInvalidaOCamposVacios_RechazaConErrorFuncional()
    {
        var lid = Guid.CreateVersion7();
        var tid = Guid.CreateVersion7();
        var cid = Guid.CreateVersion7();

        var formaInvalida = FormularioLicitud.Crear(
            lid, tid, cid, FechaOperativa, Dinero.DeDolares(5_000m), DatosValidos("CHEQUE"), FirmadoUtc);
        Assert.True(formaInvalida.EsFallo);
        Assert.Equal(FormularioLicitud.CodigoErrorForma, formaInvalida.Error.Codigo);

        var sinBeneficiario = FormularioLicitud.Crear(
            lid, tid, cid, FechaOperativa, Dinero.DeDolares(5_000m), DatosValidos() with { BeneficiarioFinal = " " }, FirmadoUtc);
        Assert.True(sinBeneficiario.EsFallo);
        Assert.Equal(FormularioLicitud.CodigoErrorDatos, sinBeneficiario.Error.Codigo);

        var sinOrigen = FormularioLicitud.Crear(
            lid, tid, cid, FechaOperativa, Dinero.DeDolares(5_000m), DatosValidos() with { OrigenFondos = "" }, FirmadoUtc);
        Assert.True(sinOrigen.EsFallo);

        var sinDestino = FormularioLicitud.Crear(
            lid, tid, cid, FechaOperativa, Dinero.DeDolares(5_000m), DatosValidos() with { DestinoFondos = null }, FirmadoUtc);
        Assert.True(sinDestino.EsFallo);

        var archivoVacio = FormularioLicitud.Crear(
            lid, tid, cid, FechaOperativa, Dinero.DeDolares(5_000m), DatosValidos(archivoId: Guid.Empty), FirmadoUtc);
        Assert.True(archivoVacio.EsFallo);
    }
}
