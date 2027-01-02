using System.Globalization;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Socios;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Gobierno;

public sealed partial class ServicioRegistrarSesionYResolucionesPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-5")]
    [Trait("Criterio", "SCRUM-43/CA-9")]
    [Trait("Criterio", "SCRUM-43/CA-11")]
    public async Task GrpcKestrelTlsSpki_FlujoCompletoRegistrarSesionYAdoptarResolucion()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Requiere Windows.");


            return;
        }

        var ct = TestContext.Current.CancellationToken;
        var claveBd = "Clave!Gobierno#2026";
        var tokenActas = SesionActual.GenerarTokenOpaco();
        var rutaCifrada = CrearBaseCifradaConEscenarioGobierno("gobierno-tls.db", claveBd, tokenActas, out var escenario, out var cargoPendienteId);

        using var rsaCa = RSA.Create(2048);
        using var rsaSrv = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var certSrv = CrearCertificadoFirmadoPorCa(certCa, rsaSrv);

        var clavePfx = "Pfx!Gobierno#2026";
        var rutaPfx = Path.Combine(CarpetaTemporal, "servidor-d4.pfx");
        await File.WriteAllBytesAsync(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx), ct);
        var rutaAlmacen = Path.Combine(CarpetaTemporal, "archivos_grpc_d4");
        var huellaSpki = CanalServicio.CalcularHuellaSpki(certCa);

        await using var aplicacion = Program.CrearAplicacion(
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ServidorGrpc.ProtegerContraseniaCertificado(clavePfx)}",
            $"--Datos:RutaBase={rutaCifrada}",
            $"--Datos:ClaveBase={claveBd}",
            "--Datos:Proteccion=Ninguna",
            $"--AlmacenArchivos:Directorio={rutaAlmacen}",
        ]);

        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>()
                .Addresses.Single();

            using var canalSinSesion = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = huellaSpki,
            });
            var clienteAnonimo = canalSinSesion.ClienteConFabrica(static invocador => new ClientePruebaGobierno(invocador));

            var reqSinSesion = CrearMensajeContrato("Gobierno.RegistrarSesionSolicitud",
                ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("organo_id", escenario.OrganoDirectivoId.ToString("D")),
                ("clase", 1),
                ("modalidad", 1),
                ("inicio_utc", AhoraBaseUtc.ToString("O", CultureInfo.InvariantCulture)),
                ("socios_habilitados", 9),
                ("presentes", 6),
                ("convocatoria_numero", 1));

            var exAnon = await Assert.ThrowsAsync<RpcException>(() =>
                clienteAnonimo.RegistrarSesionAsync(reqSinSesion, ct));
            Assert.Equal(StatusCode.Unauthenticated, exAnon.StatusCode);

            using var canalAutenticado = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = huellaSpki,
            });
            aplicacion.Services.GetRequiredService<ValidadorSesion>().RegistrarActividad(escenario.SesionActasId);
            canalAutenticado.EstablecerSesion(tokenActas);
            var cliente = canalAutenticado.ClienteConFabrica(static invocador => new ClientePruebaGobierno(invocador));

            var respOrgano = await cliente.RegistrarOrganoAsync(
                CrearMensajeContrato("Gobierno.RegistrarOrganoSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("tipo", 6),
                    ("es_unipersonal", false),
                    ("modalidad_asamblea", 1)),
                ct);
            Assert.True(LeerCampo<bool>(respOrgano, "exito"), respOrgano.ToString());
            Assert.NotEmpty(LeerCampo<string>(LeerCampo<IMessage>(respOrgano, "organo"), "organo_id"));

            var respSesion = await cliente.RegistrarSesionAsync(reqSinSesion, ct);
            Assert.True(LeerCampo<bool>(respSesion, "exito"), respSesion.ToString());
            var sesionMsg = LeerCampo<IMessage>(respSesion, "sesion");
            Assert.True(LeerCampo<bool>(sesionMsg, "quorum"));
            var sesionIdTexto = LeerCampo<string>(sesionMsg, "sesion_id");

            var bytesActa = "Acta firmada enviada por gRPC TLS + SPKI"u8.ToArray();
            var reqResolucion = CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("sesion_id", sesionIdTexto),
                ("numero", "RES-GRPC-2026-01"),
                ("materia", 7),
                ("texto", "Resolución aprobada mediante canal TLS gRPC con pinning SPKI."),
                ("votos_favor", 5),
                ("votos_contra", 1),
                ("abstenciones", 0),
                ("voto_secreto", false),
                ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                    ("nombre_archivo", "acta-grpc-01.pdf"),
                    ("clasificacion", 2),
                    ("contenido", ByteString.CopyFrom(bytesActa)),
                    ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                ("tipo_efecto", 1),
                ("concepto_cargo", CrearMensajeContrato("Gobierno.DatosConceptoCargoContrato",
                    ("codigo", "CARGO_GRPC_01"),
                    ("tipo_valor", 1),
                    ("valor", 1500L))));

            var respResolucion = await cliente.AdoptarResolucionAsync(reqResolucion, ct);
            Assert.True(LeerCampo<bool>(respResolucion, "exito"), respResolucion.ToString());
            var resMsg = LeerCampo<IMessage>(respResolucion, "resolucion");
            Assert.Equal("RES-GRPC-2026-01", LeerCampo<string>(resMsg, "numero"));
            Assert.NotEmpty(LeerCampo<string>(resMsg, "concepto_cargo_id"));
            Assert.Single(Directory.GetFiles(rutaAlmacen));

            var respCondonacion = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-GRPC-COND-02"),
                    ("materia", 8),
                    ("texto", "Condonación aprobada por canal TLS gRPC con pinning SPKI."),
                    ("votos_favor", 3),
                    ("votos_contra", 3),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("voto_dirimente_presidente", true),
                    ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-grpc-cond-02.pdf"),
                        ("clasificacion", 3),
                        ("contenido", ByteString.CopyFrom("Acta de condonación gRPC"u8.ToArray())),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 2),
                    ("cargo_socio_id", cargoPendienteId.ToString("D"))),
                ct);
            Assert.True(LeerCampo<bool>(respCondonacion, "exito"), respCondonacion.ToString());
            var condMsg = LeerCampo<IMessage>(respCondonacion, "resolucion");
            Assert.Equal(cargoPendienteId.ToString("D"), LeerCampo<string>(condMsg, "cargo_socio_condonado_id"));
            Assert.True(LeerCampo<bool>(condMsg, "voto_dirimente_presidente"));
            Assert.Equal(2, Directory.GetFiles(rutaAlmacen).Length);

            var respVotoSecretoRequerido = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-GRPC-DIG-NOSEC"),
                    ("materia", 9),
                    ("texto", "Elección de dignatario sin voto secreto por gRPC."),
                    ("votos_favor", 5),
                    ("votos_contra", 1),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-grpc-dig.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 0)),
                ct);
            Assert.False(LeerCampo<bool>(respVotoSecretoRequerido, "exito"));
            Assert.Equal("E-GOB-VOTO-SECRETO-REQUERIDO", LeerCampo<string>(LeerCampo<IMessage>(respVotoSecretoRequerido, "error"), "codigo"));

            foreach (var fechaInvalida in new[]
            {
                "2026-11-26Z",
                "16:00:00Z",
                "2026-11-26",
                "2026-11-26T16:00:00-05:00",
                "2026-11-26T16:00:00",
            })
            {
                var respFechaInvalida = await cliente.RegistrarSesionAsync(
                    CrearMensajeContrato("Gobierno.RegistrarSesionSolicitud",
                        ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                        ("organo_id", escenario.OrganoDirectivoId.ToString("D")),
                        ("clase", 1),
                        ("modalidad", 1),
                        ("inicio_utc", fechaInvalida),
                        ("socios_habilitados", 9),
                        ("presentes", 6),
                        ("convocatoria_numero", 1)),
                    ct);
                Assert.False(LeerCampo<bool>(respFechaInvalida, "exito"));
                var errMsg = LeerCampo<IMessage>(respFechaInvalida, "error");
                Assert.Equal("E-GOB-INICIO-INVALIDO", LeerCampo<string>(errMsg, "codigo"));
            }

            var respFechaFraccion = await cliente.RegistrarSesionAsync(
                CrearMensajeContrato("Gobierno.RegistrarSesionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("organo_id", escenario.OrganoDirectivoId.ToString("D")),
                    ("clase", 2),
                    ("modalidad", 2),
                    ("inicio_utc", "2026-11-26T16:00:00.123Z"),
                    ("fin_utc", "2026-11-26T17:30:00.5+00:00"),
                    ("socios_habilitados", 9),
                    ("presentes", 6),
                    ("convocatoria_numero", 1)),
                ct);
            Assert.True(LeerCampo<bool>(respFechaFraccion, "exito"), respFechaFraccion.ToString());

            var respTamanoCero = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-TAM-0"),
                    ("materia", 8),
                    ("texto", "Rechazo por tamaño cero explícito."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-tam-cero.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")),
                        ("tamano_bytes_declarado", 0L))),
                    ("tipo_efecto", 0)),
                ct);
            Assert.False(LeerCampo<bool>(respTamanoCero, "exito"));
            Assert.Equal("E-CMP-TAMANO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respTamanoCero, "error"), "codigo"));

            var respTamanoNegativo = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-TAM-NEG"),
                    ("materia", 8),
                    ("texto", "Rechazo por tamaño negativo."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-tam-neg.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")),
                        ("tamano_bytes_declarado", -1L))),
                    ("tipo_efecto", 0)),
                ct);
            Assert.False(LeerCampo<bool>(respTamanoNegativo, "exito"));
            Assert.Equal("E-CMP-TAMANO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respTamanoNegativo, "error"), "codigo"));

            var respPoliticaInvalida = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-POL"),
                    ("materia", 8),
                    ("texto", "Rechazo por política de retención inválida."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-pol-invalida.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", "no-es-uuid"))),
                    ("tipo_efecto", 0)),
                ct);
            Assert.False(LeerCampo<bool>(respPoliticaInvalida, "exito"));
            Assert.Equal("E-CMP-POLITICA-RETENCION", LeerCampo<string>(LeerCampo<IMessage>(respPoliticaInvalida, "error"), "codigo"));

            var respConservarInvalido = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-CONS"),
                    ("materia", 8),
                    ("texto", "Rechazo por fecha conservar_hasta inválida."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-cons-invalida.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")),
                        ("conservar_hasta", "2026/12/31"))),
                    ("tipo_efecto", 0)),
                ct);
            Assert.False(LeerCampo<bool>(respConservarInvalido, "exito"));
            Assert.Equal("E-CMP-FECHA-INVALIDA", LeerCampo<string>(LeerCampo<IMessage>(respConservarInvalido, "error"), "codigo"));

            var respEfectoConceptoSinDatos = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-EF-1"),
                    ("materia", 8),
                    ("texto", "Rechazo por efecto crear concepto sin datos."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-efecto-1.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respEfectoConceptoSinDatos, "exito"));
            Assert.Equal("E-GOB-EFECTO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respEfectoConceptoSinDatos, "error"), "codigo"));

            var respEfectoCondonarSinCargo = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-EF-2"),
                    ("materia", 8),
                    ("texto", "Rechazo por efecto condonar sin cargo_socio_id."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-efecto-2.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 2)),
                ct);
            Assert.False(LeerCampo<bool>(respEfectoCondonarSinCargo, "exito"));
            Assert.Equal("E-GOB-EFECTO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respEfectoCondonarSinCargo, "error"), "codigo"));

            var respEfectoNingunoConCargo = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("Gobierno.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-EF-0"),
                    ("materia", 8),
                    ("texto", "Rechazo por efecto ninguno con cargo_socio_id."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("Gobierno.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-efecto-0.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 0),
                    ("cargo_socio_id", cargoPendienteId.ToString("D"))),
                ct);
            Assert.False(LeerCampo<bool>(respEfectoNingunoConCargo, "exito"));
            Assert.Equal("E-GOB-EFECTO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respEfectoNingunoConCargo, "error"), "codigo"));

            Assert.Equal(2, Directory.GetFiles(rutaAlmacen).Length);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }

        var fabricaVerif = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaCifrada, ClaveBase = claveBd, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabricaVerif.VerificarArranque().Estado);
        using var cxVerif = fabricaVerif.Abrir();
        Assert.Equal("CONDONADO", cxVerif.ExecuteScalar<string>(
            "SELECT estado FROM per_cargo_socio WHERE cargo_socio_id = @id;",
            new { id = cargoPendienteId.ToString("D") }));
        Assert.NotNull(cxVerif.ExecuteScalar<string?>(
            "SELECT resolucion_condonacion_id FROM per_cargo_socio WHERE cargo_socio_id = @id;",
            new { id = cargoPendienteId.ToString("D") }));
    }
}
