using System.Collections;
using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.Credito;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Credito;

[Trait("Historia", "SCRUM-68")]
public sealed class ServicioCompletarExpedienteDeCreditoPruebas : BaseDePrueba
{
    private static readonly Guid IdRolOficialCredito = Guid.Parse("9798af13-7c10-5ba2-8dc0-92c718ff0a8b");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly Guid IdPoliticaContableDigital = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 15, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    [Trait("Criterio", "SCRUM-68/CA-3")]
    public async Task FlujoPrincipal_ConsultaYAdjuntaDocumentosHastaCompletarExpedienteYBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(garantesRequeridos: 0);
        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var consultaInicial = await servicio.ConsultarExpedienteParaServicio(escenario.SolicitudId, ct);
        Assert.True(consultaInicial.Exito, consultaInicial.Error?.Mensaje);
        var estadoInicial = Assert.IsType<EstadoExpedienteDto>(consultaInicial.Datos);
        Assert.Equal("INCOMPLETO", estadoInicial.Estado);
        Assert.Null(estadoInicial.FechaCierre);
        Assert.Empty(estadoInicial.DocumentosAdjuntos);
        Assert.Equal(3, estadoInicial.RequisitosAplicables.Count);
        Assert.Equal(2, estadoInicial.DocumentosFaltantes.Count);
        Assert.DoesNotContain(estadoInicial.DocumentosFaltantes, r => r.RequisitoDocumentalId == escenario.ReqGaranteId);
        Assert.DoesNotContain(estadoInicial.DocumentosFaltantes, r => r.RequisitoDocumentalId == escenario.ReqOpcionalId);

        var bytesSolicitud = "SOLICITUD_CREDITO_FIRMADA_PDF"u8.ToArray();
        var huella1 = Convert.ToHexStringLower(SHA256.HashData(bytesSolicitud));
        var cmd1 = new AdjuntarDocumentoComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.ReqSolicitudId,
            "SOLICITUD",
            new ArchivoDocumentoEntrada(
                "solicitud-credito.pdf",
                "CONFIDENCIAL",
                bytesSolicitud,
                IdPoliticaContableDigital,
                huella1,
                bytesSolicitud.LongLength));

        var resp1 = await servicio.AdjuntarDocumentoParaServicio(cmd1, ct);
        Assert.True(resp1.Exito, resp1.Error?.Mensaje);
        var doc1 = Assert.IsType<DocumentoAdjuntadoDto>(resp1.Datos);
        Assert.Equal(7, doc1.DocumentoCreditoId.Version);
        Assert.Equal("SOLICITUD", doc1.TipoDocumento);
        Assert.Equal("FORMULARIO", doc1.TipoDocumentalArchivo);
        Assert.Equal(huella1, doc1.HuellaSha256);
        Assert.Equal("INCOMPLETO", doc1.EstadoExpediente);
        Assert.Null(doc1.FechaCierreExpediente);
        Assert.Single(doc1.DocumentosFaltantes, r => r.RequisitoDocumentalId == escenario.ReqPagareId);

        var bytesPagare = "PAGARE_SUSCRITO_SOCIO_PDF"u8.ToArray();
        var huella2 = Convert.ToHexStringLower(SHA256.HashData(bytesPagare));
        var cmd2 = new AdjuntarDocumentoComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.ReqPagareId,
            "PAGARE",
            new ArchivoDocumentoEntrada(
                "pagare-suscrito.pdf",
                "CONFIDENCIAL",
                bytesPagare,
                IdPoliticaContableDigital,
                huella2,
                bytesPagare.LongLength));

        var resp2 = await servicio.AdjuntarDocumento(cmd2, ct);
        Assert.True(resp2.EsExito, resp2.EsFallo ? resp2.Error.Mensaje : string.Empty);
        var doc2 = resp2.Valor;
        Assert.Equal("PAGARE", doc2.TipoDocumento);
        Assert.Equal("PAGARE", doc2.TipoDocumentalArchivo);
        Assert.Equal("COMPLETO", doc2.EstadoExpediente);
        Assert.Equal(FechaOperativaSemilla, doc2.FechaCierreExpediente);
        Assert.Empty(doc2.DocumentosFaltantes);

        var consultaFinal = await servicio.ConsultarExpedienteParaServicio(escenario.SolicitudId, ct);
        Assert.True(consultaFinal.Exito, consultaFinal.Error?.Mensaje);
        Assert.Equal("COMPLETO", consultaFinal.Datos!.Estado);
        Assert.Equal(FechaOperativaSemilla, consultaFinal.Datos.FechaCierre);
        Assert.Equal(2, consultaFinal.Datos.DocumentosAdjuntos.Count);
        Assert.Empty(consultaFinal.Datos.DocumentosFaltantes);

        var almacen = new AlmacenArchivoDigitalLocal(almacenDir);
        Assert.Equal(bytesSolicitud, await almacen.Leer(doc1.ArchivoId, ct));
        Assert.Equal(bytesPagare, await almacen.Leer(doc2.ArchivoId, ct));

        using var cn = AbrirConexion();
        Assert.Equal(2L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cre_documento_credito WHERE expediente_credito_id = @id;",
            new { id = escenario.ExpedienteId.ToString("D") }));
        Assert.Equal("COMPLETO", cn.QuerySingle<string>(
            "SELECT estado FROM cre_expediente_credito WHERE expediente_credito_id = @id;",
            new { id = escenario.ExpedienteId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'cre_documento_credito' AND registro_id = @id;",
            new { id = doc1.DocumentoCreditoId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'cre_expediente_credito' AND accion = 'UPDATE' AND registro_id = @id;",
            new { id = escenario.ExpedienteId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    public async Task ProductoConGarante_ExigeRequisitoDeGaranteAntesDeMarcarCompleto()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(garantesRequeridos: 1);
        var (servicio, _) = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var consulta = await servicio.ConsultarExpedienteParaServicio(escenario.SolicitudId, ct);
        Assert.True(consulta.Exito, consulta.Error?.Mensaje);
        Assert.Equal(3, consulta.Datos!.DocumentosFaltantes.Count);
        Assert.Contains(consulta.Datos.DocumentosFaltantes, r => r.RequisitoDocumentalId == escenario.ReqGaranteId);

        Assert.True((await servicio.AdjuntarDocumentoParaServicio(CrearComando(escenario.SolicitudId, escenario.ReqSolicitudId, "SOLICITUD", "sol.pdf"), ct)).Exito);
        var trasPagare = await servicio.AdjuntarDocumentoParaServicio(CrearComando(escenario.SolicitudId, escenario.ReqPagareId, "PAGARE", "pag.pdf"), ct);
        Assert.True(trasPagare.Exito);
        Assert.Equal("INCOMPLETO", trasPagare.Datos!.EstadoExpediente);
        Assert.Single(trasPagare.Datos.DocumentosFaltantes, r => r.RequisitoDocumentalId == escenario.ReqGaranteId);

        var trasGarante = await servicio.AdjuntarDocumentoParaServicio(CrearComando(escenario.SolicitudId, escenario.ReqGaranteId, "CONTRATO", "garante.pdf"), ct);
        Assert.True(trasGarante.Exito);
        Assert.Equal("COMPLETO", trasGarante.Datos!.EstadoExpediente);
        Assert.Empty(trasGarante.Datos.DocumentosFaltantes);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-68/CA-2")]
    [Trait("Criterio", "SCRUM-68/CA-3")]
    public async Task ComandoRepetido_MismoIdentificador_DevuelveOriginalYRechazaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(garantesRequeridos: 0);
        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comando = CrearComando(escenario.SolicitudId, escenario.ReqSolicitudId, "SOLICITUD", "solicitud.pdf", "CONTENIDO_ORIGINAL_PDF"u8.ToArray());

        var primera = await servicio.AdjuntarDocumentoParaServicio(comando, ct);
        var repeticion = await servicio.AdjuntarDocumentoParaServicio(comando, ct);

        Assert.True(primera.Exito, primera.Error?.Mensaje);
        Assert.True(repeticion.Exito, repeticion.Error?.Mensaje);
        Assert.Equal(primera.Datos!.DocumentoCreditoId, repeticion.Datos!.DocumentoCreditoId);
        Assert.Equal(primera.Datos.ArchivoId, repeticion.Datos.ArchivoId);
        Assert.Equal(primera.Datos.HuellaSha256, repeticion.Datos.HuellaSha256);

        var conflictoContenido = comando with
        {
            Archivo = CrearArchivoEntrada("solicitud.pdf", "CONTENIDO_ALTERADO_PDF"u8.ToArray()),
        };
        var rechazoConflicto = await servicio.AdjuntarDocumentoParaServicio(conflictoContenido, ct);
        VerificarRechazo(rechazoConflicto, "E-COM-IDEMPOTENCIA-CONFLICTO");

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_documento_credito;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cmp_archivo_digital;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
        Assert.Single(Directory.GetFiles(almacenDir));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    [Trait("Criterio", "SCRUM-68/CA-2")]
    public async Task Autorizacion_SinSesionAuditorOSinPermiso_RechazaAntesDeReplayYNoPersiste()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(garantesRequeridos: 0);
        var (servicio, almacenDir) = CrearServicio();
        var comandoSinPermiso = CrearComando(escenario.SolicitudId, escenario.ReqSolicitudId, "SOLICITUD", "sin-permiso.pdf");

        // 1. Sin sesión autenticada
        var sinSesion = await servicio.AdjuntarDocumentoParaServicio(comandoSinPermiso, ct);
        VerificarRechazo(sinSesion, "E-SEG-SESION");

        // 2. Auditor es solo lectura
        using (Establecer(escenario.Auditor))
        {
            var respAuditor = await servicio.AdjuntarDocumentoParaServicio(comandoSinPermiso, ct);
            VerificarRechazo(respAuditor, "E-SEG-AUDITOR-SOLO-LECTURA");
        }

        // 3. Cajero sin rol ni permiso
        using (Establecer(escenario.Cajero))
        {
            var respCajero = await servicio.AdjuntarDocumentoParaServicio(comandoSinPermiso, ct);
            VerificarRechazo(respCajero, "E-SEG-PERMISO-DENEGADO");
        }

        VerificarSinPersistencia(comandoSinPermiso.ComandoId, almacenDir);

        // 4. Si se revoca el permiso del oficial después de confirmar, el replay también se rechaza
        var comandoConfirmado = CrearComando(escenario.SolicitudId, escenario.ReqSolicitudId, "SOLICITUD", "solicitud.pdf");
        using (Establecer(escenario.OficialCredito))
        {
            Assert.True((await servicio.AdjuntarDocumentoParaServicio(comandoConfirmado, ct)).Exito);
        }

        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE aud_usuario_rol SET hasta = '2026-11-25' WHERE usuario_id = @usuarioId AND rol_id = @rol;",
                new { usuarioId = escenario.OficialCredito.Id.ToString("D"), rol = IdRolOficialCredito.ToString("D") });
        }

        using (Establecer(escenario.OficialCredito))
        {
            var replayRevocado = await servicio.AdjuntarDocumentoParaServicio(comandoConfirmado, ct);
            VerificarRechazo(replayRevocado, "E-SEG-PERMISO-DENEGADO");
        }
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    public async Task RechazosDeNegocioYArchivo_NoDejanHuerfanosEnDiscoNiBase()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(garantesRequeridos: 0);
        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        // Solicitud inexistente
        var cmdInexistente = CrearComando(Guid.CreateVersion7(), escenario.ReqSolicitudId, "SOLICITUD", "a.pdf");
        VerificarRechazo(await servicio.AdjuntarDocumentoParaServicio(cmdInexistente, ct), "E-CRE-SOLICITUD-NO-ENCONTRADA");

        // Requisito de otro producto
        var cmdOtroProd = CrearComando(escenario.SolicitudId, escenario.ReqOtroProductoId, "CONTRATO", "otro.pdf");
        VerificarRechazo(await servicio.AdjuntarDocumentoParaServicio(cmdOtroProd, ct), "E-CRE-REQUISITO-NO-CORRESPONDE");

        // Ruta insegura / huella inconsistente / clasificación PLA / política ausente
        var cmdRuta = new AdjuntarDocumentoComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.ReqSolicitudId,
            "SOLICITUD",
            CrearArchivoEntrada("../secreto.pdf"));
        VerificarRechazo(await servicio.AdjuntarDocumentoParaServicio(cmdRuta, ct), "E-CMP-NOMBRE-ARCHIVO");

        var cmdPla = new AdjuntarDocumentoComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.ReqSolicitudId,
            "SOLICITUD",
            new ArchivoDocumentoEntrada("doc.pdf", "RESERVADA_PLA", "ABC"u8.ToArray(), IdPoliticaContableDigital));
        VerificarRechazo(await servicio.AdjuntarDocumentoParaServicio(cmdPla, ct), "E-CMP-CLASIFICACION");

        var cmdPolitica = new AdjuntarDocumentoComando(
            Guid.CreateVersion7(),
            escenario.SolicitudId,
            escenario.ReqSolicitudId,
            "SOLICITUD",
            new ArchivoDocumentoEntrada("doc.pdf", "CONFIDENCIAL", "ABC"u8.ToArray(), Guid.CreateVersion7()));
        VerificarRechazo(await servicio.AdjuntarDocumentoParaServicio(cmdPolitica, ct), "E-CMP-POLITICA-NO-ENCONTRADA");

        // Solicitud en estado EN_ANALISIS no permite adjuntar
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE cre_solicitud_credito SET estado = 'EN_ANALISIS' WHERE solicitud_id = @id;",
                new { id = escenario.SolicitudId.ToString("D") });
        }

        var cmdEstado = CrearComando(escenario.SolicitudId, escenario.ReqSolicitudId, "SOLICITUD", "tarde.pdf");
        VerificarRechazo(await servicio.AdjuntarDocumentoParaServicio(cmdEstado, ct), "E-CRE-SOLICITUD-ESTADO");

        VerificarSinPersistencia(cmdEstado.ComandoId, almacenDir);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    [Trait("Criterio", "SCRUM-68/CA-3")]
    public async Task DisparadoresBase_InmutableSinBorradoYSesion_SeTraducenSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(garantesRequeridos: 0);
        var (servicio, _) = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var resp = await servicio.AdjuntarDocumentoParaServicio(
            CrearComando(escenario.SolicitudId, escenario.ReqSolicitudId, "SOLICITUD", "solicitud.pdf"),
            ct);
        Assert.True(resp.Exito, resp.Error?.Mensaje);
        var documentoId = resp.Datos!.DocumentoCreditoId;

        var traductor = new TraductorErrores();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        // 1. E-DAT-002: cre_documento_credito es inmutable
        var exUpdate = Assert.Throws<SqliteException>(() =>
            cn.Execute("UPDATE cre_documento_credito SET tipo = 'ACTA' WHERE documento_credito_id = @id;", new { id = documentoId.ToString("D") }));
        var errUpdate = traductor.Traducir(exUpdate);
        Assert.Equal("E-DAT-002", errUpdate.Codigo);
        Assert.DoesNotContain("cre_documento_credito", errUpdate.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 2. E-DAT-001: cre_documento_credito no eliminable
        var exDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM cre_documento_credito WHERE documento_credito_id = @id;", new { id = documentoId.ToString("D") }));
        var errDelete = traductor.Traducir(exDelete);
        Assert.Equal("E-DAT-001", errDelete.Codigo);
        Assert.DoesNotContain("cre_documento_credito", errDelete.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 3. E-SEG-001: cmp_archivo_digital exige actor coincidente con ctx_sesion()
        var exActor = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO cmp_archivo_digital (
                    archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                    registrado_en, registrado_por, politica_retencion_id
                ) VALUES (
                    @archivoId, 'suplantado.pdf', 'CONTRATO', 'INTERNA', @huella, 10,
                    @ahora, @actorDistinto, @politica
                );
                """,
                new
                {
                    archivoId = Guid.CreateVersion7().ToString("D"),
                    huella = new string('a', 64),
                    ahora = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                    actorDistinto = escenario.OficialCredito.Id.ToString("D"),
                    politica = IdPoliticaContableDigital.ToString("D"),
                }));
        var errActor = traductor.Traducir(exActor);
        Assert.Equal("E-SEG-001", errActor.Codigo);
        Assert.DoesNotContain("cmp_archivo_digital", errActor.Mensaje, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Servicio")]
    [Trait("Criterio", "SCRUM-68/CA-1")]
    [Trait("Criterio", "SCRUM-68/CA-2")]
    public async Task CreditoGrpc_YModuloCredito_ResuelvenDependenciasYEjecutanContratoCompleto()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(garantesRequeridos: 0);
        var almacenDir = Path.Combine(CarpetaTemporal, "almacen_grpc");

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = CarpetaTemporal,
            EnvironmentName = "Development",
        });
        builder.Configuration["AlmacenArchivos:Directorio"] = almacenDir;
        builder.Services.AddGrpc();
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        builder.Services.AddSingleton(fabrica);
        Assert.Contains(modulos, m => m is ModuloCredito);

        await using var app = builder.Build();
        RegistroServicios.Mapear(app, modulos);

        var rutas = ((IEndpointRouteBuilder)app).DataSources.SelectMany(f => f.Endpoints).OfType<RouteEndpoint>().ToArray();
        Assert.Single(rutas, r => r.RoutePattern.RawText == "/sicafin.credito.v1.ServicioCredito/ConsultarExpediente");
        Assert.Single(rutas, r => r.RoutePattern.RawText == "/sicafin.credito.v1.ServicioCredito/AdjuntarDocumento");

        using var alcance = app.Services.CreateScope();
        var grpc = ActivatorUtilities.CreateInstance<CreditoGrpc>(alcance.ServiceProvider);
        var contexto = new ContextoGrpc(ct);

        using var sesion = Establecer(escenario.OficialCredito);

        // Consulta inicial gRPC
        var respConsulta = await InvocarGrpcAsync(
            grpc,
            nameof(CreditoGrpc.ConsultarExpediente),
            CrearContrato("Credito.ConsultarExpedienteSolicitud", ("solicitud_id", escenario.SolicitudId.ToString("D"))),
            contexto);

        Assert.True(LeerCampo<bool>(respConsulta, "exito"));
        Assert.Equal("EstadoExpedienteCreditoIncompleto", LeerCampo<object>(respConsulta, "estado").ToString());
        Assert.Equal(2, ((IList)respConsulta.Descriptor.FindFieldByName("documentos_faltantes").Accessor.GetValue(respConsulta)).Count);

        // Error de sintaxis UUID en borde gRPC
        var respUuidInvalido = await InvocarGrpcAsync(
            grpc,
            nameof(CreditoGrpc.ConsultarExpediente),
            CrearContrato("Credito.ConsultarExpedienteSolicitud", ("solicitud_id", "no-es-uuid")),
            contexto);
        Assert.False(LeerCampo<bool>(respUuidInvalido, "exito"));
        Assert.Equal("E-CRE-SOLICITUD-ID", LeerCampo<string>(LeerCampo<IMessage>(respUuidInvalido, "error"), "codigo"));

        // Adjuntar documento vía gRPC + replay idempotente
        var bytes = "PAGARE_GRPC_D5_2_PDF"u8.ToArray();
        var huella = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var archivoContrato = CrearContrato(
            "Credito.ArchivoDocumentoCreditoContrato",
            ("nombre_archivo", "pagare-grpc.pdf"),
            ("clasificacion", ObtenerEnum("Credito.ClasificacionDocumentoCreditoContrato", "ClasificacionDocumentoCreditoConfidencial")),
            ("contenido", ByteString.CopyFrom(bytes)),
            ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")),
            ("huella_sha256_esperada", huella),
            ("tamano_bytes_declarado", bytes.LongLength));

        var comandoId = Guid.CreateVersion7();
        var solAdjuntar = CrearContrato(
            "Credito.AdjuntarDocumentoSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", comandoId.ToString("D")))),
            ("solicitud_id", escenario.SolicitudId.ToString("D")),
            ("requisito_documental_id", escenario.ReqPagareId.ToString("D")),
            ("tipo_documento", ObtenerEnum("Credito.TipoDocumentoCreditoContrato", "TipoDocumentoCreditoPagare")),
            ("archivo", archivoContrato));

        var respAdj = await InvocarGrpcAsync(grpc, nameof(CreditoGrpc.AdjuntarDocumento), solAdjuntar, contexto);
        Assert.True(LeerCampo<bool>(respAdj, "exito"));
        var docMsg = LeerCampo<IMessage>(respAdj, "documento");
        Assert.Equal(huella, LeerCampo<string>(docMsg, "huella_sha256"));
        Assert.Equal("EstadoExpedienteCreditoIncompleto", LeerCampo<object>(docMsg, "estado_expediente").ToString());
        Assert.Single((IList)docMsg.Descriptor.FindFieldByName("documentos_faltantes").Accessor.GetValue(docMsg));

        var respReplay = await InvocarGrpcAsync(grpc, nameof(CreditoGrpc.AdjuntarDocumento), solAdjuntar, contexto);
        Assert.True(LeerCampo<bool>(respReplay, "exito"));
        Assert.Equal(
            LeerCampo<string>(docMsg, "documento_credito_id"),
            LeerCampo<string>(LeerCampo<IMessage>(respReplay, "documento"), "documento_credito_id"));
    }

    private (ServicioCompletarExpedienteDeCredito Servicio, string AlmacenDir) CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var almacenDir = Path.Combine(CarpetaTemporal, "almacen_archivos");
        var consultas = new ConsultaSql(fabrica);
        var docRepo = new DocumentoCreditoRepositorio();

        var servicio = new ServicioCompletarExpedienteDeCredito(
            ejecutor,
            uow,
            traductor,
            new SolicitudCreditoRepositorio(),
            new ExpedienteCreditoRepositorio(docRepo),
            docRepo,
            new ArchivoDigitalRepositorio(),
            new AlmacenArchivoDigitalLocal(almacenDir),
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            reloj);

        return (servicio, almacenDir);
    }

    private EscenarioD52 PrepararEscenario(int garantesRequeridos)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var oficial = SembrarUsuario(cn, tx, "oficial.d52", "1740000001", IdRolOficialCredito, "OFICIAL_CREDITO");
        var auditor = SembrarUsuario(cn, tx, "auditor.d52", "1740000002", IdRolAuditor, "AUDITOR");
        var cajero = SembrarUsuario(cn, tx, "cajero.d52", "1740000003", IdRolCajero, "CAJERO");

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
            new
            {
                rol = IdRolOficialCredito.ToString("D"),
                permiso = ServicioCompletarExpedienteDeCredito.PermisoCompletarExpedienteDeCredito,
            },
            tx);

        // Órgano, sesión, resolución y manual de crédito para FK de cre_solicitud_credito
        var organoId = Guid.CreateVersion7();
        var sesionGobId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var manualId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var productoId = Guid.CreateVersion7();
        var otroProductoId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var expedienteId = Guid.CreateVersion7();
        var reqSolicitudId = Guid.CreateVersion7();
        var reqPagareId = Guid.CreateVersion7();
        var reqOpcionalId = Guid.CreateVersion7();
        var reqGaranteId = Guid.CreateVersion7();
        var reqOtroProductoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionGobId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', 5, 5, 1, 1);

            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionGobId, 'RES-CRED-001', 'REGLAMENTO', 'Aprueba manual y producto de crédito', 5, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo)
            VALUES (@manualId, 'CREDITO');

            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucionId, '2026-01-05');

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@productoId, 'CREDITO', 'CRED-CONS-01', 'Crédito de Consumo Base', 'EN_EVALUACION', 0, @resolucionId, '2026-01-05');

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@otroProductoId, 'CREDITO', 'CRED-MICRO-01', 'Microcrédito Alterno', 'EN_EVALUACION', 0, @resolucionId, '2026-01-05');

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@productoId, @segmentoId, 'Crédito de Consumo Base', 'FRANCES', 15000000, 1000000, 36, 0, @garantesRequeridos, @resolucionId);

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@otroProductoId, @segmentoId, 'Microcrédito Alterno', 'ALEMAN', 18000000, 500000, 24, 0, 0, @resolucionId);

            INSERT INTO cre_requisito_documental (requisito_documental_id, producto_id, documento, obligatorio, aplica_garante)
            VALUES (@reqSolicitudId, @productoId, 'Solicitud de crédito firmada', 1, 0);

            INSERT INTO cre_requisito_documental (requisito_documental_id, producto_id, documento, obligatorio, aplica_garante)
            VALUES (@reqPagareId, @productoId, 'Pagaré suscrito por el socio', 1, 0);

            INSERT INTO cre_requisito_documental (requisito_documental_id, producto_id, documento, obligatorio, aplica_garante)
            VALUES (@reqOpcionalId, @productoId, 'Croquis domiciliario opcional', 0, 0);

            INSERT INTO cre_requisito_documental (requisito_documental_id, producto_id, documento, obligatorio, aplica_garante)
            VALUES (@reqGaranteId, @productoId, 'Respaldo de garante', 1, 1);

            INSERT INTO cre_requisito_documental (requisito_documental_id, producto_id, documento, obligatorio, aplica_garante)
            VALUES (@reqOtroProductoId, @otroProductoId, 'Requisito de otro producto', 1, 0);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSocioId, 'N', 'C', '1750000001', 'María', 'Quispe',
                '1989-03-14', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 95000, 0, '2026-01-01T00:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaSocioId, 'SOC-D52-001', '2024-01-15', 'ACTIVO', 0);

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, estado
            ) VALUES (
                @solicitudId, @socioId, @productoId, @versionManualId, 200000, 12,
                'Capital de trabajo para tienda', 35000, 1500000, 0, 'INGRESADA'
            );

            INSERT INTO cre_expediente_credito (expediente_credito_id, solicitud_id, ubicacion_fisica, estado, fecha_cierre)
            VALUES (@expedienteId, @solicitudId, 'Archivador Crédito 01 - Gaveta A', 'INCOMPLETO', NULL);
            """,
            new
            {
                organoId = organoId.ToString("D"),
                sesionGobId = sesionGobId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                manualId = manualId.ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                productoId = productoId.ToString("D"),
                otroProductoId = otroProductoId.ToString("D"),
                segmentoId = IdSegmentoConsumo.ToString("D"),
                garantesRequeridos,
                reqSolicitudId = reqSolicitudId.ToString("D"),
                reqPagareId = reqPagareId.ToString("D"),
                reqOpcionalId = reqOpcionalId.ToString("D"),
                reqGaranteId = reqGaranteId.ToString("D"),
                reqOtroProductoId = reqOtroProductoId.ToString("D"),
                personaSocioId = personaSocioId.ToString("D"),
                socioId = socioId.ToString("D"),
                solicitudId = solicitudId.ToString("D"),
                expedienteId = expedienteId.ToString("D"),
            },
            tx);

        tx.Commit();
        return new EscenarioD52(
            oficial,
            auditor,
            cajero,
            solicitudId,
            expedienteId,
            productoId,
            reqSolicitudId,
            reqPagareId,
            reqOpcionalId,
            reqGaranteId,
            reqOtroProductoId);
    }

    private static UsuarioPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombre,
        string identificacion,
        Guid rolId,
        string nombreRol)
    {
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre, nombreRol);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Usuario',
                '1990-01-15', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @ahora, '127.0.0.1', 'Prueba D5.2', 'EXITO', @huella);
            """,
            new
            {
                personaId = Guid.CreateVersion7().ToString("D"),
                identificacion,
                nombre,
                usuarioId = usuario.Id.ToString("D"),
                rolId = rolId.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = usuario.SesionId.ToString("D"),
                ahora = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            },
            tx);
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, [usuario.Rol]);

    private static AdjuntarDocumentoComando CrearComando(
        Guid solicitudId,
        Guid requisitoId,
        string tipoDocumento,
        string nombreArchivo,
        byte[]? contenido = null) =>
        new(
            Guid.CreateVersion7(),
            solicitudId,
            requisitoId,
            tipoDocumento,
            CrearArchivoEntrada(nombreArchivo, contenido));

    private static ArchivoDocumentoEntrada CrearArchivoEntrada(string nombreArchivo, byte[]? contenido = null)
    {
        var bytes = contenido ?? "DOCUMENTO_HABILITANTE_D52_PDF"u8.ToArray();
        var huella = Convert.ToHexStringLower(SHA256.HashData(bytes));
        return new ArchivoDocumentoEntrada(
            nombreArchivo,
            "CONFIDENCIAL",
            bytes,
            IdPoliticaContableDigital,
            huella,
            bytes.LongLength);
    }

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigoEsperado)
    {
        Assert.True(respuesta.EsFallo);
        Assert.Equal(default, respuesta.Datos);
        Assert.False(respuesta.Error!.EsTecnico);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

    private void VerificarSinPersistencia(Guid comandoId, string almacenDir)
    {
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_documento_credito;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cmp_archivo_digital;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comandoId.ToString("D") }));
        if (Directory.Exists(almacenDir))
        {
            Assert.Empty(Directory.GetFiles(almacenDir));
        }
    }

    private static IMessage CrearContrato(string nombreRelativo, params (string Campo, object Valor)[] campos)
    {
        var tipo = typeof(CreditoGrpc).Assembly
            .GetReferencedAssemblies()
            .Select(System.Reflection.Assembly.Load)
            .Select(a => a.GetType($"SICAFIN.Contratos.{nombreRelativo}"))
            .First(t => t is not null)!;

        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in campos)
        {
            instancia.Descriptor.FindFieldByName(campo).Accessor.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static object ObtenerEnum(string nombreRelativo, string miembro)
    {
        var tipo = typeof(CreditoGrpc).Assembly
            .GetReferencedAssemblies()
            .Select(System.Reflection.Assembly.Load)
            .Select(a => a.GetType($"SICAFIN.Contratos.{nombreRelativo}"))
            .First(t => t is not null)!;

        return Enum.Parse(tipo, miembro);
    }

    private static T LeerCampo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static async Task<IMessage> InvocarGrpcAsync(
        object grpc,
        string nombreMetodo,
        IMessage solicitud,
        ServerCallContext contexto)
    {
        var metodo = grpc.GetType().GetMethod(nombreMetodo, [solicitud.GetType(), typeof(ServerCallContext)])!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, contexto])!;
        return (IMessage)await tarea;
    }

    private sealed class ContextoGrpc(CancellationToken token) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.credito.v1.ServicioCredito/AdjuntarDocumento";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => token;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new("prueba", []);

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre, string Rol);

    private sealed record EscenarioD52(
        UsuarioPrueba OficialCredito,
        UsuarioPrueba Auditor,
        UsuarioPrueba Cajero,
        Guid SolicitudId,
        Guid ExpedienteId,
        Guid ProductoId,
        Guid ReqSolicitudId,
        Guid ReqPagareId,
        Guid ReqOpcionalId,
        Guid ReqGaranteId,
        Guid ReqOtroProductoId);
}
