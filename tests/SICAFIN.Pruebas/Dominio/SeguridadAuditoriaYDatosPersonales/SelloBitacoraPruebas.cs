using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Pruebas.Dominio.SeguridadAuditoriaYDatosPersonales;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-61")]
public sealed class SelloBitacoraPruebas
{
    private static readonly DateOnly Fecha = new(2026, 12, 4);
    private static readonly string HashA = new('a', 64);
    private static readonly string HashB = new('b', 64);

    [Fact]
    public void Crear_ConDatosValidos_ConstruyeElSelloSinArchivo()
    {
        var selloId = Guid.CreateVersion7();

        var resultado = SelloBitacora.Crear(selloId, Fecha, 1, 10, HashA);

        Assert.True(resultado.EsExito);
        Assert.Equal(selloId, resultado.Valor.SelloId);
        Assert.Equal(Fecha, resultado.Valor.Fecha);
        Assert.Equal(1, resultado.Valor.EventoDesde);
        Assert.Equal(10, resultado.Valor.EventoHasta);
        Assert.Equal(HashA, resultado.Valor.HashRaiz);
        Assert.Null(resultado.Valor.ArchivoId);
    }

    [Theory]
    [InlineData(0, 1, "E-AUD-SELLO-RANGO")]
    [InlineData(5, 4, "E-AUD-SELLO-RANGO")]
    public void Crear_ConRangoInvalido_Rechaza(long desde, long hasta, string codigo)
    {
        var resultado = SelloBitacora.Crear(Guid.CreateVersion7(), Fecha, desde, hasta, HashA);

        Assert.True(resultado.EsFallo);
        Assert.Equal(codigo, resultado.Error.Codigo);
    }

    [Fact]
    public void Crear_ConIdentificadorFechaOHashInvalido_Rechaza()
    {
        Assert.Equal("E-AUD-SELLO-ID", SelloBitacora.Crear(Guid.Empty, Fecha, 1, 2, HashA).Error.Codigo);
        Assert.Equal("E-AUD-SELLO-FECHA", SelloBitacora.Crear(Guid.CreateVersion7(), default, 1, 2, HashA).Error.Codigo);
        Assert.Equal("E-AUD-SELLO-HASH", SelloBitacora.Crear(Guid.CreateVersion7(), Fecha, 1, 2, "abc").Error.Codigo);
    }

    [Fact]
    public void SellarEventos_CadenaValidaSinSello_CalculaHashRaizYSellaTodosLosEventos()
    {
        var sesion = Guid.CreateVersion7();
        var politica = Guid.CreateVersion7();
        var eventos = new[]
        {
            new EventoBitacora(1, sesion, politica, DateTimeOffset.UtcNow, "aud_rol", "r1", "INSERT", null, "{}", null, null, HashA, null),
            new EventoBitacora(2, sesion, politica, DateTimeOffset.UtcNow, "aud_rol", "r2", "INSERT", null, "{}", null, HashA, HashB, null),
        };
        var selloId = Guid.CreateVersion7();

        var resultado = SelloBitacora.SellarEventos(selloId, Fecha, eventos);

        Assert.True(resultado.EsExito);
        Assert.Equal(1, resultado.Valor.EventoDesde);
        Assert.Equal(2, resultado.Valor.EventoHasta);
        Assert.Equal(64, resultado.Valor.HashRaiz.Length);
        Assert.All(eventos, e => Assert.Equal(selloId, e.SelloId));
    }

    [Fact]
    public void SellarEventos_SinEventos_Rechaza()
    {
        var resultado = SelloBitacora.SellarEventos(Guid.CreateVersion7(), Fecha, []);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-AUD-SIN-EVENTOS", resultado.Error.Codigo);
    }

    [Fact]
    public void SellarEventos_CadenaRota_RechazaSinSellarNingunEvento()
    {
        var sesion = Guid.CreateVersion7();
        var politica = Guid.CreateVersion7();
        var eventos = new[]
        {
            new EventoBitacora(1, sesion, politica, DateTimeOffset.UtcNow, "aud_rol", "r1", "INSERT", null, "{}", null, null, HashA, null),
            new EventoBitacora(2, sesion, politica, DateTimeOffset.UtcNow, "aud_rol", "r2", "INSERT", null, "{}", null, new string('c', 64), HashB, null),
        };

        var resultado = SelloBitacora.SellarEventos(Guid.CreateVersion7(), Fecha, eventos);

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Aud008, resultado.Error.Codigo);
        Assert.All(eventos, e => Assert.Null(e.SelloId));
    }

    [Fact]
    public void SellarEventos_ConEventoYaSellado_RechazaConAud009SinMutarOtrosEventos()
    {
        var sesion = Guid.CreateVersion7();
        var politica = Guid.CreateVersion7();
        var selloPrevio = Guid.CreateVersion7();
        var eventos = new[]
        {
            new EventoBitacora(1, sesion, politica, DateTimeOffset.UtcNow, "aud_rol", "r1", "INSERT", null, "{}", null, null, HashA, null),
            new EventoBitacora(2, sesion, politica, DateTimeOffset.UtcNow, "aud_rol", "r2", "INSERT", null, "{}", null, HashA, HashB, selloPrevio),
        };

        var resultado = SelloBitacora.SellarEventos(Guid.CreateVersion7(), Fecha, eventos);

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Aud009, resultado.Error.Codigo);
        Assert.Null(eventos[0].SelloId);
        Assert.Equal(selloPrevio, eventos[1].SelloId);
    }

    [Fact]
    public void AdjuntarComprobante_UnaVezAsociaYSegundaVezRechazaConAud007()
    {
        var sello = SelloBitacora.Crear(Guid.CreateVersion7(), Fecha, 1, 2, HashA).Valor;
        var comprobante1 = ArchivoDigital.Crear(
            Guid.CreateVersion7(),
            "comprobante-1.json",
            TipoDocumental.Evidencia,
            ClasificacionArchivo.Interna,
            HashA,
            128,
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            Guid.CreateVersion7()).Valor;
        var comprobante2 = ArchivoDigital.Crear(
            Guid.CreateVersion7(),
            "comprobante-2.json",
            TipoDocumental.Evidencia,
            ClasificacionArchivo.Interna,
            HashB,
            128,
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            Guid.CreateVersion7()).Valor;

        var nulo = sello.AdjuntarComprobante(null);
        Assert.True(nulo.EsFallo);
        Assert.Equal("E-AUD-COMPROBANTE-REQUERIDO", nulo.Error.Codigo);

        var primera = sello.AdjuntarComprobante(comprobante1);
        Assert.True(primera.EsExito);
        Assert.Equal(comprobante1.ArchivoId, sello.ArchivoId);

        var segunda = sello.AdjuntarComprobante(comprobante2);
        Assert.True(segunda.EsFallo);
        Assert.Equal(CodigosError.Aud007, segunda.Error.Codigo);
        Assert.Equal(comprobante1.ArchivoId, sello.ArchivoId);
    }
}
