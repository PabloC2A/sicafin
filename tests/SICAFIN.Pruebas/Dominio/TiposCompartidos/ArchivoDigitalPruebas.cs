using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Pruebas.Dominio.TiposCompartidos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-40")]
public sealed class ArchivoDigitalPruebas
{
    private static readonly string HuellaValida = new('a', 64);

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public void Crear_DatosValidos_NormalizaCamposYMapeaTextosCanonicos()
    {
        var archivoId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var politicaId = Guid.CreateVersion7();
        var fecha = new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.FromHours(-5));
        var conservarHasta = new DateOnly(2041, 11, 27);

        var resultado = ArchivoDigital.Crear(
            archivoId,
            "  consentimiento-firmado.pdf  ",
            TipoDocumental.Formulario,
            ClasificacionArchivo.Confidencial,
            $" {HuellaValida} ",
            tamanoBytes: 1024,
            fecha,
            usuarioId,
            politicaId,
            conservarHasta);

        Assert.True(resultado.EsExito);
        Assert.Equal("consentimiento-firmado.pdf", resultado.Valor.Nombre);
        Assert.Equal(HuellaValida, resultado.Valor.Huella);
        Assert.Equal(TimeSpan.Zero, resultado.Valor.RegistradoEnUtc.Offset);
        Assert.Equal("FORMULARIO", resultado.Valor.TipoDocumentalComoTexto());
        Assert.Equal("CONFIDENCIAL", resultado.Valor.ClasificacionComoTexto());
        Assert.Equal(conservarHasta, resultado.Valor.ConservarHasta);
    }

    [Theory]
    [InlineData("aaaa", "E-CMP-HUELLA-INVALIDA")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", "E-CMP-HUELLA-INVALIDA")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz", "E-CMP-HUELLA-INVALIDA")]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public void Crear_HuellaInvalida_RechazaSinExcepcion(string huella, string codigoEsperado)
    {
        var resultado = ArchivoDigital.Crear(
            Guid.CreateVersion7(),
            "consentimiento.pdf",
            TipoDocumental.Formulario,
            ClasificacionArchivo.Confidencial,
            huella,
            tamanoBytes: 120,
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            Guid.CreateVersion7());

        Assert.True(resultado.EsFallo);
        Assert.Equal(codigoEsperado, resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public void Crear_LimitesYCamposObligatorios_RechazaInvariantesRotas()
    {
        var ahora = DateTimeOffset.UtcNow;
        var usr = Guid.CreateVersion7();
        var pol = Guid.CreateVersion7();

        Assert.Equal("E-CMP-ARCHIVO-ID", ArchivoDigital.Crear(Guid.Empty, "a.pdf", TipoDocumental.Acta, ClasificacionArchivo.Interna, HuellaValida, 10, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-NOMBRE-ARCHIVO", ArchivoDigital.Crear(Guid.CreateVersion7(), "   ", TipoDocumental.Acta, ClasificacionArchivo.Interna, HuellaValida, 10, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-NOMBRE-ARCHIVO", ArchivoDigital.Crear(Guid.CreateVersion7(), new string('x', 201), TipoDocumental.Acta, ClasificacionArchivo.Interna, HuellaValida, 10, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-TAMANO-INVALIDO", ArchivoDigital.Crear(Guid.CreateVersion7(), "a.pdf", TipoDocumental.Acta, ClasificacionArchivo.Interna, HuellaValida, -1, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-SEG-SESION", ArchivoDigital.Crear(Guid.CreateVersion7(), "a.pdf", TipoDocumental.Acta, ClasificacionArchivo.Interna, HuellaValida, 10, ahora, Guid.Empty, pol).Error.Codigo);
        Assert.Equal("E-CMP-POLITICA-RETENCION", ArchivoDigital.Crear(Guid.CreateVersion7(), "a.pdf", TipoDocumental.Acta, ClasificacionArchivo.Interna, HuellaValida, 10, ahora, usr, Guid.Empty).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public void Parsear_EnumTexto_AceptaCanonicosYRechazaDesconocidos()
    {
        Assert.Equal(TipoDocumental.Formulario, ArchivoDigital.ParsearTipoDocumental("formulario").Valor);
        Assert.Equal(TipoDocumental.EstadoFinanciero, ArchivoDigital.ParsearTipoDocumental("ESTADO_FINANCIERO").Valor);
        Assert.Equal("E-CMP-TIPO-DOCUMENTAL", ArchivoDigital.ParsearTipoDocumental("OTRO").Error.Codigo);

        Assert.Equal(ClasificacionArchivo.Confidencial, ArchivoDigital.ParsearClasificacion("confidencial").Valor);
        Assert.Equal(ClasificacionArchivo.ReservadaPla, ArchivoDigital.ParsearClasificacion("RESERVADA_PLA").Valor);
        Assert.Equal("E-CMP-CLASIFICACION", ArchivoDigital.ParsearClasificacion("SECRETA").Error.Codigo);
    }
}
