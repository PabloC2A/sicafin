using System.Globalization;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Convertidores;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class FormatosYFechasEscritorioPruebas
{
    [Theory]
    [InlineData("2026-11-27", "27/11/2026")]
    [InlineData("2024-02-29T23:15:01Z", "29/02/2024 23:15:01Z")]
    [InlineData("sin-fecha", "sin-fecha")]
    [InlineData("", "")]
    public void FechaVisibleFormatear_ConvierteTextoCivilEInstantesSegunFormato(string entrada, string esperado)
    {
        var resultado = FechaVisible.Formatear(entrada);

        Assert.Equal(esperado, resultado);
    }

    [Fact]
    public void FechaVisibleFormatear_FormateaTiposFuertementeTipadosYNulos()
    {
        var fecha = new DateOnly(2026, 12, 3);
        var fechaHora = new DateTime(2026, 12, 3, 14, 5, 9, DateTimeKind.Utc);
        var offset = new DateTimeOffset(2026, 12, 3, 14, 5, 9, TimeSpan.Zero);

        Assert.Equal("03/12/2026", FechaVisible.Formatear(fecha));
        Assert.Equal("03/12/2026 14:05:09", FechaVisible.Formatear(fechaHora));
        Assert.Equal("03/12/2026 14:05:09 +00:00", FechaVisible.Formatear(offset));
        Assert.Equal(string.Empty, FechaVisible.Formatear(null));
    }

    [Theory]
    [InlineData("03/12/2026", null, "2026-12-03")]
    [InlineData("31/02/2026", null, "31/02/2026")]
    [InlineData("03/12/2026 23:15:01Z", "InstanteUtc", "2026-12-03T23:15:01Z")]
    [InlineData("invalido", "InstanteUtc", "invalido")]
    public void FechaVisibleConverterConvertBack_NormalizaSoloFechasValidas(
        string entrada,
        string? parametro,
        string esperado)
    {
        var convertidor = FechaVisibleConverter.Instancia;

        var resultado = convertidor.ConvertBack(entrada, typeof(string), parametro, CultureInfo.InvariantCulture);

        Assert.Equal(esperado, resultado);
    }

    [Theory]
    [InlineData("125.50", false, true, 12550L)]
    [InlineData("0", false, false, 0L)]
    [InlineData("0.00", true, true, 0L)]
    [InlineData("-10.00", true, false, 0L)]
    [InlineData("10.123", false, false, 0L)]
    public void FormatosOperativosTryParseCentavos_ValidaMontosYDecimales(
        string texto,
        bool permitirCero,
        bool esperadoValido,
        long esperadoCentavos)
    {
        var valido = FormatosOperativos.TryParseCentavos(texto, out var centavos, permitirCero);

        Assert.Equal(esperadoValido, valido);
        if (esperadoValido)
        {
            Assert.Equal(esperadoCentavos, centavos);
        }
    }

    [Theory]
    [InlineData("12.3456", false, true, 123456L)]
    [InlineData("0", false, false, 0L)]
    [InlineData("0", true, true, 0L)]
    public void FormatosOperativosTryParsePorcentajeMillonesimas_RespetaEscalaYCero(
        string texto,
        bool permitirCero,
        bool esperadoValido,
        long esperadoMillonesimas)
    {
        var valido = FormatosOperativos.TryParsePorcentajeMillonesimas(texto, out var millonesimas, permitirCero);

        Assert.Equal(esperadoValido, valido);
        Assert.Equal("$ 15.00", FormatosOperativos.FormatearDolares(1500));
        Assert.Equal("12.35 %", FormatosOperativos.FormatearPorcentaje(123456));
        if (esperadoValido)
        {
            Assert.Equal(esperadoMillonesimas, millonesimas);
        }
    }

    [Fact]
    public void FormatosOperativosTryParseUuidLista_DeduplicaYRechazaEntradasInvalidas()
    {
        var u1 = Guid.CreateVersion7().ToString("D");
        var u2 = Guid.CreateVersion7().ToString("D");

        var ok = FormatosOperativos.TryParseUuidLista($"{u1}, {u2}\n{u1}", opcional: false, out var lista);
        var invalido = FormatosOperativos.TryParseUuidLista($"{u1}, no-es-uuid", opcional: true, out var vacia);
        var vacioOpcional = FormatosOperativos.TryParseUuidLista("   ", opcional: true, out var listaVacia);

        Assert.True(ok);
        Assert.Equal([u1, u2], lista);
        Assert.False(invalido);
        Assert.Empty(vacia);
        Assert.True(vacioOpcional);
        Assert.Empty(listaVacia);
    }

    [Theory]
    [InlineData("../secreto.pdf")]
    [InlineData("carpeta/archivo.pdf")]
    [InlineData("   ")]
    public async Task FormatosOperativosLeerArchivoDigital_RechazaNombresInsegurosOSinContenido(string nombreArchivo)
    {
        await using var stream = new MemoryStream([1, 2, 3]);

        var resultado = await FormatosOperativos.LeerArchivoDigitalAsync(
            nombreArchivo,
            stream,
            limiteBytes: 1024,
            TestContext.Current.CancellationToken);

        Assert.Null(resultado.Archivo);
        Assert.False(string.IsNullOrWhiteSpace(resultado.ErrorMensaje));
    }

    [Fact]
    public async Task FormatosOperativosLeerArchivoDigital_RechazaVacioYCalculaSha256EnArchivoValido()
    {
        await using var vacio = new MemoryStream();
        await using var valido = new MemoryStream([10, 20, 30, 40]);

        var resVacio = await FormatosOperativos.LeerArchivoDigitalAsync("vacio.pdf", vacio, 1024, TestContext.Current.CancellationToken);
        var resValido = await FormatosOperativos.LeerArchivoDigitalAsync(" respaldo.pdf ", valido, 1024, TestContext.Current.CancellationToken);

        Assert.Null(resVacio.Archivo);
        Assert.NotNull(resVacio.ErrorMensaje);
        Assert.NotNull(resValido.Archivo);
        Assert.Null(resValido.ErrorMensaje);
        Assert.Equal("respaldo.pdf", resValido.Archivo.Nombre);
        Assert.Equal(4L, resValido.Archivo.TamanoBytes);
        Assert.Equal(64, resValido.Archivo.HuellaSha256.Length);
    }
}
