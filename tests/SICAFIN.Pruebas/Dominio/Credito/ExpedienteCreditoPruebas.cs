using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;

using SICAFIN.Dominio.GestionDocumental;

using SICAFIN.Dominio.Productos;


namespace SICAFIN.Pruebas.Dominio.Credito;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-68")]
public sealed class ExpedienteCreditoPruebas
{
    private static readonly DateOnly FechaBase = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    public void RequisitoDocumental_Crear_ValidaCamposObligatoriosYLongitud()
    {
        var reqId = Guid.CreateVersion7();
        var prodId = Guid.CreateVersion7();

        var ok = RequisitoDocumental.Crear(reqId, prodId, "  Pagaré firmado  ", obligatorio: true, aplicaGarante: false);
        Assert.True(ok.EsExito);
        Assert.Equal("Pagaré firmado", ok.Valor.Documento);
        Assert.True(ok.Valor.Obligatorio);
        Assert.False(ok.Valor.AplicaGarante);

        Assert.Equal("E-CRE-REQUISITO-ID", RequisitoDocumental.Crear(Guid.Empty, prodId, "Doc", true, false).Error.Codigo);
        Assert.Equal("E-CRE-PRODUCTO-ID", RequisitoDocumental.Crear(reqId, Guid.Empty, "Doc", true, false).Error.Codigo);
        Assert.Equal("E-CRE-REQUISITO-DOCUMENTO", RequisitoDocumental.Crear(reqId, prodId, "  ", true, false).Error.Codigo);
        Assert.Equal("E-CRE-REQUISITO-DOCUMENTO", RequisitoDocumental.Crear(reqId, prodId, new string('a', 201), true, false).Error.Codigo);
    }

    [Theory]
    [InlineData("SOLICITUD", TipoDocumentoCredito.Solicitud, TipoDocumental.Formulario)]
    [InlineData("CONTRATO", TipoDocumentoCredito.Contrato, TipoDocumental.Contrato)]
    [InlineData("PAGARE", TipoDocumentoCredito.Pagare, TipoDocumental.Pagare)]
    [InlineData("TABLA", TipoDocumentoCredito.Tabla, TipoDocumental.Reporte)]
    [InlineData("AVALUO", TipoDocumentoCredito.Avaluo, TipoDocumental.Informe)]
    [InlineData("BURO", TipoDocumentoCredito.Buro, TipoDocumental.Informe)]
    [InlineData("ACTA", TipoDocumentoCredito.Acta, TipoDocumental.Acta)]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    public void DocumentoCredito_ParsearYMapeoTipoDocumental_RespetaCatalogo(
        string texto,
        TipoDocumentoCredito esperado,
        TipoDocumental tipoArchivoEsperado)
    {
        var parsed = DocumentoCredito.ParsearTipo(texto.ToLowerInvariant());
        Assert.True(parsed.EsExito);
        Assert.Equal(esperado, parsed.Valor);
        Assert.Equal(tipoArchivoEsperado, DocumentoCredito.MapearATipoDocumental(parsed.Valor));

        var invalido = DocumentoCredito.ParsearTipo("OTRO_TIPO");
        Assert.True(invalido.EsFallo);
        Assert.Equal("E-CRE-TIPO-DOCUMENTO", invalido.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    public void ExpedienteCredito_Faltantes_EvaluaObligatoriosYGaranteYCompletaAlCubrirTodos()
    {
        var productoId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var reqSolicitud = RequisitoDocumental.Crear(Guid.CreateVersion7(), productoId, "Solicitud firmada", obligatorio: true, aplicaGarante: false).Valor;
        var reqPagare = RequisitoDocumental.Crear(Guid.CreateVersion7(), productoId, "Pagaré suscrito", obligatorio: true, aplicaGarante: false).Valor;
        var reqOpcional = RequisitoDocumental.Crear(Guid.CreateVersion7(), productoId, "Croquis domiciliario", obligatorio: false, aplicaGarante: false).Valor;
        var reqGarante = RequisitoDocumental.Crear(Guid.CreateVersion7(), productoId, "Cédula del garante", obligatorio: true, aplicaGarante: true).Valor;

        var expedienteSinGarante = ExpedienteCredito.Crear(
            Guid.CreateVersion7(),
            solicitudId,
            "Archivo Central A-01",
            [reqSolicitud, reqPagare, reqOpcional, reqGarante],
            requiereGarante: false).Valor;

        Assert.Equal(EstadoExpedienteCredito.Incompleto, expedienteSinGarante.Estado);
        Assert.Null(expedienteSinGarante.FechaCierre);
        Assert.Equal(3, expedienteSinGarante.RequisitosAplicables().Count);
        Assert.Equal([reqSolicitud.RequisitoDocumentalId, reqPagare.RequisitoDocumentalId],
            expedienteSinGarante.Faltantes().Select(r => r.RequisitoDocumentalId));

        var archivo1 = CrearArchivo(TipoDocumental.Formulario, "solicitud.pdf");
        var res1 = expedienteSinGarante.AdjuntarDocumento(Guid.CreateVersion7(), reqSolicitud, TipoDocumentoCredito.Solicitud, archivo1, FechaBase);
        Assert.True(res1.EsExito);
        Assert.Equal(EstadoExpedienteCredito.Incompleto, expedienteSinGarante.Estado);
        Assert.Null(expedienteSinGarante.FechaCierre);
        Assert.Single(expedienteSinGarante.Faltantes(), r => r.RequisitoDocumentalId == reqPagare.RequisitoDocumentalId);

        var archivo2 = CrearArchivo(TipoDocumental.Pagare, "pagare.pdf");
        var res2 = expedienteSinGarante.AdjuntarDocumento(Guid.CreateVersion7(), reqPagare, TipoDocumentoCredito.Pagare, archivo2, FechaBase);
        Assert.True(res2.EsExito);
        Assert.Equal(EstadoExpedienteCredito.Completo, expedienteSinGarante.Estado);
        Assert.Equal(FechaBase, expedienteSinGarante.FechaCierre);
        Assert.Empty(expedienteSinGarante.Faltantes());
    }

    [Fact]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    public void ExpedienteCredito_ConGarante_ExigeRequisitoDeGaranteParaCerrar()
    {
        var productoId = Guid.CreateVersion7();
        var reqSocio = RequisitoDocumental.Crear(Guid.CreateVersion7(), productoId, "Solicitud", obligatorio: true, aplicaGarante: false).Valor;
        var reqGarante = RequisitoDocumental.Crear(Guid.CreateVersion7(), productoId, "Respaldo garante", obligatorio: true, aplicaGarante: true).Valor;

        var expediente = ExpedienteCredito.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Archivo B-02",
            [reqSocio, reqGarante],
            requiereGarante: true).Valor;

        Assert.Equal(2, expediente.Faltantes().Count);

        Assert.True(expediente.AdjuntarDocumento(Guid.CreateVersion7(), reqSocio, TipoDocumentoCredito.Solicitud, CrearArchivo(TipoDocumental.Formulario, "sol.pdf"), FechaBase).EsExito);
        Assert.Equal(EstadoExpedienteCredito.Incompleto, expediente.Estado);
        Assert.Single(expediente.Faltantes(), r => r.RequisitoDocumentalId == reqGarante.RequisitoDocumentalId);

        Assert.True(expediente.AdjuntarDocumento(Guid.CreateVersion7(), reqGarante, TipoDocumentoCredito.Contrato, CrearArchivo(TipoDocumental.Contrato, "gar.pdf"), FechaBase.AddDays(1)).EsExito);
        Assert.Equal(EstadoExpedienteCredito.Completo, expediente.Estado);
        Assert.Equal(FechaBase.AddDays(1), expediente.FechaCierre);
        Assert.Empty(expediente.Faltantes());
    }

    [Theory]
    [InlineData(EstadoSolicitudCredito.EnAnalisis)]
    [InlineData(EstadoSolicitudCredito.Aprobada)]
    [InlineData(EstadoSolicitudCredito.Negada)]
    [InlineData(EstadoSolicitudCredito.Desistida)]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    public void SolicitudCredito_AdjuntarDocumento_RechazaSiSolicitudNoEstaIngresada(EstadoSolicitudCredito estadoNoValido)
    {
        var productoId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var req = RequisitoDocumental.Crear(Guid.CreateVersion7(), productoId, "Solicitud", obligatorio: true, aplicaGarante: false).Valor;
        var expediente = ExpedienteCredito.Crear(Guid.CreateVersion7(), solicitudId, "Gaveta 1", [req]).Valor;

        var solicitud = SolicitudCredito.Reconstruir(
            solicitudId,
            Guid.CreateVersion7(),
            productoId,
            Guid.CreateVersion7(),
            Dinero.DeDolares(1500m),
            12,
            "Capital de trabajo",
            Dinero.DeDolares(300m),
            Tasa.DePorcentaje(2m),
            socioEsDignatario: false,
            resolucionId: null,
            estadoNoValido,
            expediente);

        var resultado = solicitud.AdjuntarDocumento(
            Guid.CreateVersion7(),
            req,
            TipoDocumentoCredito.Solicitud,
            CrearArchivo(TipoDocumental.Formulario, "sol.pdf"),
            FechaBase);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-CRE-SOLICITUD-ESTADO", resultado.Error.Codigo);
        Assert.Empty(expediente.Documentos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    public void SolicitudCredito_AdjuntarDocumento_RechazaRequisitoDeOtroProducto()
    {
        var productoId = Guid.CreateVersion7();
        var otroProductoId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var reqPropio = RequisitoDocumental.Crear(Guid.CreateVersion7(), productoId, "Solicitud", obligatorio: true, aplicaGarante: false).Valor;
        var reqAjeno = RequisitoDocumental.Crear(Guid.CreateVersion7(), otroProductoId, "Otro", obligatorio: true, aplicaGarante: false).Valor;
        var expediente = ExpedienteCredito.Crear(Guid.CreateVersion7(), solicitudId, "Gaveta 2", [reqPropio]).Valor;

        var solicitud = SolicitudCredito.Crear(
            solicitudId,
            Guid.CreateVersion7(),
            productoId,
            Guid.CreateVersion7(),
            Dinero.DeDolares(1000m),
            6,
            "Comercio",
            Dinero.DeDolares(250m),
            Tasa.DePorcentaje(1m),
            socioEsDignatario: false,
            expediente).Valor;

        var resultado = solicitud.AdjuntarDocumento(
            Guid.CreateVersion7(),
            reqAjeno,
            TipoDocumentoCredito.Contrato,
            CrearArchivo(TipoDocumental.Contrato, "otro.pdf"),
            FechaBase);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-CRE-REQUISITO-NO-CORRESPONDE", resultado.Error.Codigo);
    }

    private static ArchivoDigital CrearArchivo(TipoDocumental tipo, string nombre) =>
        ArchivoDigital.RegistrarDocumento(
            Guid.CreateVersion7(),
            nombre,
            tipo,
            ClasificacionArchivo.Confidencial,
            "CONTENIDO_PRUEBA_EXPEDIENTE"u8,
            new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero),
            Guid.CreateVersion7(),
            Guid.CreateVersion7()).Valor;
}
