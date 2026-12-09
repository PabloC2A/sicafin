using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Pruebas.Dominio.CajaYTesoreria;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-35")]
public sealed class CajaPruebas
{
    [Theory]
    [InlineData(TipoCaja.Ventanilla, "VENTANILLA", 0L)]
    [InlineData(TipoCaja.Fondo, "FONDO", 500_000L)]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void Crear_DatosValidos_ConstruyeCajaYFormateaTipo(
        TipoCaja tipo,
        string textoEsperado,
        long limiteCentavos)
    {
        var cajaId = Guid.CreateVersion7();
        var oficinaId = Guid.CreateVersion7();
        var limite = Dinero.DeCentavos(limiteCentavos);

        var resultado = Caja.Crear(cajaId, oficinaId, tipo, limite);

        Assert.True(resultado.EsExito);
        Assert.Equal(cajaId, resultado.Valor.CajaId);
        Assert.Equal(oficinaId, resultado.Valor.OficinaId);
        Assert.Equal(tipo, resultado.Valor.Tipo);
        Assert.Equal(limite, resultado.Valor.LimiteEfectivo);
        Assert.Equal(textoEsperado, resultado.Valor.TipoComoTexto());
        Assert.Equal(textoEsperado, Caja.FormatearTipo(tipo));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void Crear_EntradasInvalidas_RechazaConCodigosDeDominio()
    {
        var oficinaValida = Guid.CreateVersion7();

        var idVacio = Caja.Crear(Guid.Empty, oficinaValida, TipoCaja.Ventanilla, Dinero.DeDolares(100m));
        Assert.True(idVacio.EsFallo);
        Assert.Equal("E-TES-CAJA-ID-INVALIDO", idVacio.Error.Codigo);

        var oficinaVacia = Caja.Crear(Guid.CreateVersion7(), Guid.Empty, TipoCaja.Ventanilla, Dinero.DeDolares(100m));
        Assert.True(oficinaVacia.EsFallo);
        Assert.Equal("E-TES-CAJA-OFICINA-INVALIDA", oficinaVacia.Error.Codigo);

        var tipoInvalido = Caja.Crear(Guid.CreateVersion7(), oficinaValida, (TipoCaja)99, Dinero.DeDolares(100m));
        Assert.True(tipoInvalido.EsFallo);
        Assert.Equal("E-TES-CAJA-TIPO-INVALIDO", tipoInvalido.Error.Codigo);

        var limiteNegativo = Caja.Crear(Guid.CreateVersion7(), oficinaValida, TipoCaja.Fondo, Dinero.DeCentavos(-1));
        Assert.True(limiteNegativo.EsFallo);
        Assert.Equal("E-TES-CAJA-LIMITE-INVALIDO", limiteNegativo.Error.Codigo);

        var limiteExcedido = Caja.Crear(
            Guid.CreateVersion7(),
            oficinaValida,
            TipoCaja.Fondo,
            Dinero.DeCentavos(Caja.MontoMaximoCentavos + 1));
        Assert.True(limiteExcedido.EsFallo);
        Assert.Equal("E-TES-CAJA-LIMITE-INVALIDO", limiteExcedido.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void Actualizar_ValidaYRechazaSinAlterarEstadoPrevio()
    {
        var oficinaInicial = Guid.CreateVersion7();
        var oficinaNueva = Guid.CreateVersion7();
        var caja = Caja.Crear(Guid.CreateVersion7(), oficinaInicial, TipoCaja.Ventanilla, Dinero.DeDolares(250m)).Valor;

        var rechazo = caja.Actualizar(oficinaNueva, TipoCaja.Fondo, Dinero.DeCentavos(-50));
        Assert.True(rechazo.EsFallo);
        Assert.Equal("E-TES-CAJA-LIMITE-INVALIDO", rechazo.Error.Codigo);
        Assert.Equal(oficinaInicial, caja.OficinaId);
        Assert.Equal(TipoCaja.Ventanilla, caja.Tipo);
        Assert.Equal(25_000L, caja.LimiteEfectivo.Centavos);

        var exito = caja.Actualizar(oficinaNueva, TipoCaja.Fondo, Dinero.DeDolares(1_500m));
        Assert.True(exito.EsExito);
        Assert.Equal(oficinaNueva, caja.OficinaId);
        Assert.Equal(TipoCaja.Fondo, caja.Tipo);
        Assert.Equal(150_000L, caja.LimiteEfectivo.Centavos);
    }

    [Theory]
    [InlineData("ventanilla", TipoCaja.Ventanilla)]
    [InlineData(" FONDO ", TipoCaja.Fondo)]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void ParsearTipo_ValoresValidos_ResuelveEnum(string entrada, TipoCaja esperado)
    {
        var resultado = Caja.ParsearTipo(entrada);

        Assert.True(resultado.EsExito);
        Assert.Equal(esperado, resultado.Valor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("BOVEDA")]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void ParsearTipo_ValoresInvalidos_RechazaConETesCajaTipoInvalido(string? entrada)
    {
        var resultado = Caja.ParsearTipo(entrada);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-TES-CAJA-TIPO-INVALIDO", resultado.Error.Codigo);
    }
}
