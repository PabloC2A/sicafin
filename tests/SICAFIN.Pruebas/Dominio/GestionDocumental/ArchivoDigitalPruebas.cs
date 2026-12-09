using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;

namespace SICAFIN.Pruebas.Dominio.GestionDocumental;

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

    [Fact]
    [Trait("Historia", "SCRUM-39")]
    [Trait("Criterio", "SCRUM-39/CA-1")]
    public void CrearValidandoContenido_BytesYHuella_ValidaIntegridadYRechazaInconsistencias()
    {
        var contenido = "Respaldo firmado"u8.ToArray();
        var huella = System.Security.Cryptography.SHA256.HashData(contenido);
        var huellaHex = Convert.ToHexStringLower(huella);
        var ahora = DateTimeOffset.UtcNow;
        var usr = Guid.CreateVersion7();
        var pol = Guid.CreateVersion7();

        var valido = ArchivoDigital.CrearValidandoContenido(
            Guid.CreateVersion7(), "respaldo.pdf", "FORMULARIO", "CONFIDENCIAL",
            huellaHex, contenido.LongLength, contenido, ahora, usr, pol);
        Assert.True(valido.EsExito, valido.EsFallo ? valido.Error.Mensaje : string.Empty);

        var huellaInconsistente = ArchivoDigital.CrearValidandoContenido(
            Guid.CreateVersion7(), "respaldo.pdf", "FORMULARIO", "CONFIDENCIAL",
            new string('0', 64), contenido.LongLength, contenido, ahora, usr, pol);
        Assert.Equal("E-CMP-HUELLA-INCONSISTENTE", huellaInconsistente.Error.Codigo);

        var tamanoInconsistente = ArchivoDigital.CrearValidandoContenido(
            Guid.CreateVersion7(), "respaldo.pdf", "FORMULARIO", "CONFIDENCIAL",
            huellaHex, 999, contenido, ahora, usr, pol);
        Assert.Equal("E-CMP-TAMANO-INCONSISTENTE", tamanoInconsistente.Error.Codigo);

        var vacio = ArchivoDigital.CrearValidandoContenido(
            Guid.CreateVersion7(), "respaldo.pdf", "FORMULARIO", "CONFIDENCIAL",
            null, 0, [], ahora, usr, pol);
        Assert.Equal("E-CMP-RESPALDO-VACIO", vacio.Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-43")]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public void RegistrarActa_ValidaTamanioRutasClasificacionEIntegridad()
    {
        var contenido = "Acta aprobada de asamblea general"u8.ToArray();
        var huella = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(contenido));
        var ahora = DateTimeOffset.UtcNow;
        var usr = Guid.CreateVersion7();
        var pol = Guid.CreateVersion7();

        var valido = ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(),
            "  acta-asamblea-01.pdf  ",
            ClasificacionArchivo.Interna,
            contenido,
            ahora,
            usr,
            pol,
            huellaEsperada: huella.ToUpperInvariant(),
            tamanoDeclarado: contenido.LongLength);

        Assert.True(valido.EsExito, valido.EsFallo ? valido.Error.Mensaje : string.Empty);
        Assert.Equal(TipoDocumental.Acta, valido.Valor.TipoDocumental);
        Assert.Equal("ACTA", valido.Valor.TipoDocumentalComoTexto());
        Assert.Equal("acta-asamblea-01.pdf", valido.Valor.Nombre);
        Assert.Equal(huella, valido.Valor.Huella);

        Assert.Equal("E-CMP-CLASIFICACION", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "acta.pdf", ClasificacionArchivo.ReservadaPla, contenido, ahora, usr, pol).Error.Codigo);

        Assert.Equal("E-CMP-NOMBRE-ARCHIVO", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "../acta.pdf", ClasificacionArchivo.Interna, contenido, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-NOMBRE-ARCHIVO", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "dir/acta.pdf", ClasificacionArchivo.Interna, contenido, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-NOMBRE-ARCHIVO", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "dir\\acta.pdf", ClasificacionArchivo.Interna, contenido, ahora, usr, pol).Error.Codigo);

        Assert.Equal("E-CMP-CONTENIDO-VACIO", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "acta.pdf", ClasificacionArchivo.Interna, ReadOnlySpan<byte>.Empty, ahora, usr, pol).Error.Codigo);

        var excedido = new byte[ArchivoDigital.TamanoMaximoActaBytes + 1];
        excedido[0] = 0x25;
        Assert.Equal("E-CMP-TAMANO-EXCEDIDO", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "acta-grande.pdf", ClasificacionArchivo.Interna, excedido, ahora, usr, pol).Error.Codigo);

        Assert.Equal("E-CMP-HUELLA-INCONSISTENTE", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "acta.pdf", ClasificacionArchivo.Interna, contenido, ahora, usr, pol, huellaEsperada: new string('f', 64)).Error.Codigo);

        Assert.Equal("E-CMP-TAMANO-INCONSISTENTE", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "acta.pdf", ClasificacionArchivo.Interna, contenido, ahora, usr, pol, tamanoDeclarado: 999).Error.Codigo);
        Assert.Equal("E-CMP-TAMANO-INCONSISTENTE", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "acta.pdf", ClasificacionArchivo.Interna, contenido, ahora, usr, pol, tamanoDeclarado: 0).Error.Codigo);
        Assert.Equal("E-CMP-TAMANO-INCONSISTENTE", ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(), "acta.pdf", ClasificacionArchivo.Interna, contenido, ahora, usr, pol, tamanoDeclarado: -5).Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-107")]
    [Trait("Criterio", "SCRUM-107/CA-1")]
    public void RegistrarEvidencia_ValidaContenidoRutasClasificacionYTipoEvidencia()
    {
        var contenido = "Certificado de cumplimiento del requisito"u8.ToArray();
        var huella = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(contenido));
        var ahora = DateTimeOffset.UtcNow;
        var usr = Guid.CreateVersion7();
        var pol = Guid.CreateVersion7();

        var valido = ArchivoDigital.RegistrarEvidencia(
            Guid.CreateVersion7(),
            "  certificado-requisito.pdf  ",
            ClasificacionArchivo.Confidencial,
            contenido,
            ahora,
            usr,
            pol,
            huellaEsperada: huella,
            tamanoDeclarado: contenido.LongLength);

        Assert.True(valido.EsExito, valido.EsFallo ? valido.Error.Mensaje : string.Empty);
        Assert.Equal(TipoDocumental.Evidencia, valido.Valor.TipoDocumental);
        Assert.Equal("EVIDENCIA", valido.Valor.TipoDocumentalComoTexto());
        Assert.Equal("certificado-requisito.pdf", valido.Valor.Nombre);
        Assert.Equal(huella, valido.Valor.Huella);

        Assert.Equal("E-CMP-CLASIFICACION", ArchivoDigital.RegistrarEvidencia(
            Guid.CreateVersion7(), "ev.pdf", ClasificacionArchivo.ReservadaPla, contenido, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-NOMBRE-ARCHIVO", ArchivoDigital.RegistrarEvidencia(
            Guid.CreateVersion7(), "../ev.pdf", ClasificacionArchivo.Interna, contenido, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-CONTENIDO-VACIO", ArchivoDigital.RegistrarEvidencia(
            Guid.CreateVersion7(), "ev.pdf", ClasificacionArchivo.Interna, ReadOnlySpan<byte>.Empty, ahora, usr, pol).Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-68")]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    public void RegistrarDocumento_ValidaContenidoRutasClasificacionYTipoDocumental()
    {
        var contenido = "Solicitud de credito firmada por el socio"u8.ToArray();
        var huella = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(contenido));
        var ahora = DateTimeOffset.UtcNow;
        var usr = Guid.CreateVersion7();
        var pol = Guid.CreateVersion7();

        var valido = ArchivoDigital.RegistrarDocumento(
            Guid.CreateVersion7(),
            "  solicitud-socio.pdf  ",
            TipoDocumental.Formulario,
            ClasificacionArchivo.Confidencial,
            contenido,
            ahora,
            usr,
            pol,
            huellaEsperada: huella,
            tamanoDeclarado: contenido.LongLength);

        Assert.True(valido.EsExito, valido.EsFallo ? valido.Error.Mensaje : string.Empty);
        Assert.Equal(TipoDocumental.Formulario, valido.Valor.TipoDocumental);
        Assert.Equal("FORMULARIO", valido.Valor.TipoDocumentalComoTexto());
        Assert.Equal("solicitud-socio.pdf", valido.Valor.Nombre);
        Assert.Equal(huella, valido.Valor.Huella);

        Assert.Equal("E-CMP-CLASIFICACION", ArchivoDigital.RegistrarDocumento(
            Guid.CreateVersion7(), "doc.pdf", TipoDocumental.Contrato, ClasificacionArchivo.ReservadaPla, contenido, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-NOMBRE-ARCHIVO", ArchivoDigital.RegistrarDocumento(
            Guid.CreateVersion7(), "../doc.pdf", TipoDocumental.Pagare, ClasificacionArchivo.Interna, contenido, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-CONTENIDO-VACIO", ArchivoDigital.RegistrarDocumento(
            Guid.CreateVersion7(), "doc.pdf", TipoDocumental.Informe, ClasificacionArchivo.Interna, ReadOnlySpan<byte>.Empty, ahora, usr, pol).Error.Codigo);
        Assert.Equal("E-CMP-HUELLA-INCONSISTENTE", ArchivoDigital.RegistrarDocumento(
            Guid.CreateVersion7(), "doc.pdf", TipoDocumental.Acta, ClasificacionArchivo.Interna, contenido, ahora, usr, pol, huellaEsperada: new string('0', 64)).Error.Codigo);
    }
}
