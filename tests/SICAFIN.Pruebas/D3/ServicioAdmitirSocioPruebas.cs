using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.D3;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D3;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-41")]
public sealed class ServicioAdmitirSocioPruebas : BaseDePrueba
{
    private static readonly Guid RolSecretarioId = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid RolCajeroId = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid PoliticaRetencionId = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-41/CA-1")]
    [Trait("Criterio", "SCRUM-41/CA-5")]
    [Trait("Criterio", "SCRUM-41/CA-6")]
    public async Task AdmitirSocio_FlujoPrincipalEIdempotencia_PersisteSocioVinculoHistorialArchivosYBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var escenario = PrepararEscenario(hashClave, otorgarPermisoSecretario: true, tipoEntidad: "AHORRO", tipoVinculo: "GREMIO");
        var personaAspiranteId = InsertarPersona(
            "N", "C", "0901020305", "Gabriela", "Salazar Ortiz", null,
            diligenciaResultado: "CONFORME", coincidenciaListas: false, incluirConsultas: true);

        var carpetaAlmacen = Path.Combine(CarpetaTemporal, "archivos_ca1");
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var almacen = new AlmacenArchivoDigitalLocal(carpetaAlmacen);
        var servicio = CrearServicioAdmitirSocio(reloj, almacen);

        var bytesSolicitud = Encoding.UTF8.GetBytes("%PDF-1.4\nSolicitud firmada Gabriela Salazar.\n");
        var bytesEvidencia = Encoding.UTF8.GetBytes("%PDF-1.4\nCertificado gremio vigente.\n");
        var huellaSol = Convert.ToHexStringLower(SHA256.HashData(bytesSolicitud));
        var huellaEv = Convert.ToHexStringLower(SHA256.HashData(bytesEvidencia));

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var comando = new AdmitirSocioComando(
                Guid.CreateVersion7(),
                personaAspiranteId,
                new ArchivoAdmisionEntrada("solicitud-gabriela.pdf", "CONFIDENCIAL", bytesSolicitud, PoliticaRetencionId, huellaSol, bytesSolicitud.LongLength),
                new ArchivoAdmisionEntrada("evidencia-gremio.pdf", "CONFIDENCIAL", bytesEvidencia, PoliticaRetencionId, huellaEv, bytesEvidencia.LongLength),
                escenario.ResolucionDirectivoId,
                escenario.VinculoId,
                escenario.DignatarioVigenteId,
                "Certificado laboral del gremio 2026",
                FechaOperativaSemilla.AddDays(-1));

            var resp = await servicio.AdmitirParaServicio(comando, ct);
            Assert.True(resp.Exito, resp.EsFallo ? resp.Error.Mensaje : string.Empty);

            var socio = resp.Datos!;
            Assert.Equal(personaAspiranteId, socio.PersonaId);
            Assert.Equal("SOC-000002", socio.NumeroSocio);
            Assert.Equal("ACTIVO", socio.Estado);
            Assert.Equal(FechaOperativaSemilla, socio.FechaIngreso);
            Assert.Equal(escenario.ResolucionDirectivoId, socio.ResolucionId);
            Assert.Equal("GREMIO", socio.VerificacionVinculo.TipoVinculo);
            Assert.Equal(escenario.DignatarioVigenteId, socio.VerificacionVinculo.CertificadoPor);
            Assert.Equal(FechaOperativaSemilla.AddMonths(12), socio.VerificacionVinculo.ProximaRevision);
            Assert.Contains($"solicitud_archivo_id={socio.VerificacionVinculo.ArchivoSolicitudId:D}", socio.VerificacionVinculo.Evidencia, StringComparison.Ordinal);

            // CA-5: comando repetido con mismo ComandoId devuelve exactamente el mismo resultado y no duplica filas.
            var reenvio = await servicio.AdmitirParaServicio(comando, ct);
            Assert.True(reenvio.Exito, reenvio.EsFallo ? reenvio.Error.Mensaje : string.Empty);
            Assert.Equal(socio.SocioId, reenvio.Datos!.SocioId);
            Assert.Equal(socio.NumeroSocio, reenvio.Datos.NumeroSocio);
            Assert.Equal(socio.HistId, reenvio.Datos.HistId);
            Assert.Equal(socio.VerificacionVinculo.VerificacionVinculoId, reenvio.Datos.VerificacionVinculo.VerificacionVinculoId);

            // CA-5: mismo ComandoId con carga distinta falla por conflicto de idempotencia.
            var conflicto = await servicio.AdmitirParaServicio(
                comando with { DescripcionEvidencia = "Otra evidencia distinta" },
                ct);
            Assert.True(conflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

            // ComandoId vacío debe rechazarse explícitamente.
            var sinComando = await servicio.AdmitirParaServicio(comando with { ComandoId = Guid.Empty }, ct);
            Assert.True(sinComando.EsFallo);
            Assert.Equal("E-COM-COMANDO-ID", sinComando.Error.Codigo);
        }

        Assert.Equal(1L, ContarFilas($"per_socio WHERE persona_id = '{personaAspiranteId:D}' AND estado = 'ACTIVO'"));
        Assert.Equal(1L, ContarFilas($"per_verificacion_vinculo v JOIN per_socio s ON s.socio_id = v.socio_id WHERE s.persona_id = '{personaAspiranteId:D}'"));
        Assert.Equal(1L, ContarFilas($"per_socio_estado_hist h JOIN per_socio s ON s.socio_id = h.socio_id WHERE s.persona_id = '{personaAspiranteId:D}' AND h.causa = 'ADMISION' AND h.estado_anterior = 'ACTIVO' AND h.estado_nuevo = 'ACTIVO'"));
        Assert.Equal(2, Directory.GetFiles(carpetaAlmacen).Length);
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-41/CA-2")]
    [Trait("Criterio", "SCRUM-41/CA-6")]
    public async Task AdmitirSocio_DiligenciaNoConformeOCoincidenciaEnListas_RechazaSinEscribirNiCrearAlertasYDevuelveAviso()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var escenario = PrepararEscenario(hashClave, otorgarPermisoSecretario: true, tipoEntidad: "COMUNAL", tipoVinculo: "GEOGRAFICO");
        var personaSinDiligenciaId = InsertarPersona("N", "C", "0901020305", "Luis", "Vega", null, diligenciaResultado: null, coincidenciaListas: false, incluirConsultas: false);
        var personaNoConformeId = InsertarPersona("N", "C", "0901020313", "Rosa", "Mora", null, diligenciaResultado: "NO_CONFORME", coincidenciaListas: false, incluirConsultas: true);
        var personaCoincidenciaId = InsertarPersona("N", "C", "0901020321", "Pedro", "Lozano", null, diligenciaResultado: null, coincidenciaListas: true, incluirConsultas: true);

        var carpetaAlmacen = Path.Combine(CarpetaTemporal, "archivos_ca2");
        var almacen = new AlmacenArchivoDigitalLocal(carpetaAlmacen);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioAdmitirSocio(reloj, almacen);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var resSinDd = await servicio.AdmitirParaServicio(CrearComandoBase(personaSinDiligenciaId, escenario), ct);
            Assert.True(resSinDd.EsFallo);
            Assert.Equal("E-PER-DILIGENCIA-NO-CONFORME", resSinDd.Error.Codigo);
            Assert.Contains("Oficial de Cumplimiento", resSinDd.Error.Mensaje, StringComparison.Ordinal);

            var resNoConforme = await servicio.AdmitirParaServicio(CrearComandoBase(personaNoConformeId, escenario), ct);
            Assert.True(resNoConforme.EsFallo);
            Assert.Equal("E-PER-DILIGENCIA-NO-CONFORME", resNoConforme.Error.Codigo);
            Assert.NotNull(ServicioAdmitirSocio.ObtenerAvisoOficialCumplimiento(resNoConforme.Error.Codigo));

            // gRPC devuelve el aviso tipado en AdmitirSocioRespuesta.AvisoOficialCumplimiento para PantallaSocios.
            var grpc = new SociosGrpc(
                CrearServicioConsentimientos(reloj, almacen),
                CrearServicioRegistrarPersona(reloj, almacen),
                servicio);
            var reqCoincidenciaGrpc = CrearSolicitudAdmitirGrpc(Guid.CreateVersion7(), personaCoincidenciaId, escenario.ResolucionDirectivoId);
            var respGrpc = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.AdmitirSocio), reqCoincidenciaGrpc, new ContextoLlamadaGrpcPrueba(ct));

            Assert.False((bool)ObtenerPropiedad(respGrpc, "Exito")!);
            Assert.Equal("E-PER-COINCIDENCIA-LISTAS", ObtenerCodigoErrorContrato(respGrpc));
            var avisoGrpc = (string)ObtenerPropiedad(respGrpc, "AvisoOficialCumplimiento")!;
            Assert.Contains("Oficial de Cumplimiento", avisoGrpc, StringComparison.Ordinal);
        }

        Assert.Equal(0L, ContarFilas($"per_socio WHERE persona_id IN ('{personaSinDiligenciaId:D}', '{personaNoConformeId:D}', '{personaCoincidenciaId:D}')"));
        Assert.Equal(0L, ContarFilas("pla_alerta_lavado"));
        Assert.Equal(0L, ContarFilas("cmp_archivo_digital"));
        Assert.False(Directory.Exists(carpetaAlmacen) && Directory.GetFiles(carpetaAlmacen).Length > 0);
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-41/CA-3")]
    public async Task AdmitirSocio_SinVinculoVigenteOIncompatibleConTipoEntidad_RechazaConErrorFuncional()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        // 1. Sin vínculo común configurado
        var escSinVinculo = PrepararEscenario(hashClave, otorgarPermisoSecretario: true, tipoEntidad: "AHORRO", tipoVinculo: null);
        var personaId = InsertarPersona("N", "C", "0901020305", "Elena", "Quintero", null, "CONFORME", coincidenciaListas: false, incluirConsultas: true);

        var almacen = new AlmacenArchivoDigitalLocal(Path.Combine(CarpetaTemporal, "archivos_ca3"));
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioAdmitirSocio(reloj, almacen);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var sinVinculo = await servicio.AdmitirParaServicio(CrearComandoBase(personaId, escSinVinculo), ct);
            Assert.True(sinVinculo.EsFallo);
            Assert.Equal("E-PER-VINCULO-NO-VIGENTE", sinVinculo.Error.Codigo);

            // 2. Vínculo incompatible con COMUNAL (ej. GREMIO en lugar de GEOGRAFICO)
            Guid vinculoIncompatibleId;
            using (var cn = AbrirConexion())
            using (var tx = cn.BeginTransaction(deferred: false))
            {
                SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
                vinculoIncompatibleId = Guid.CreateVersion7();
                cn.Execute(
                    """
                    INSERT INTO reg_vinculo_comun (vinculo_id, institucion_id, tipo, entidad_referencia, documento_legal, vigente_desde)
                    VALUES (@vinculoId, @institucionId, 'GREMIO', 'Gremio incompatible', 'Estatuto', '2026-01-01');
                    """,
                    new { vinculoId = vinculoIncompatibleId.ToString("D"), institucionId = escSinVinculo.InstitucionId.ToString("D") },
                    tx);
                cn.Execute("UPDATE reg_institucion SET tipo_entidad = 'COMUNAL';", transaction: tx);
                tx.Commit();
            }

            var incompatible = await servicio.AdmitirParaServicio(
                CrearComandoBase(personaId, escSinVinculo) with { VinculoId = vinculoIncompatibleId },
                ct);
            Assert.True(incompatible.EsFallo);
            Assert.Equal(CodigosError.Reg002, incompatible.Error.Codigo);
        }

        Assert.Equal(0L, ContarFilas($"per_socio WHERE persona_id = '{personaId:D}'"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-41/CA-4")]
    [Trait("Criterio", "SCRUM-41/CA-6")]
    public async Task AdmitirSocio_PersonaJuridicaYDisparadoresSqlite_DevuelvenCodigoFuncionalSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var escenario = PrepararEscenario(hashClave, otorgarPermisoSecretario: true, tipoEntidad: "COMUNAL", tipoVinculo: "GEOGRAFICO");
        var personaJuridicaId = InsertarPersona(
            "J", "R", "0991234567001", "Comercial", null, "Comercial del Sur S.A.",
            "CONFORME", coincidenciaListas: false, incluirConsultas: true);
        var personaNaturalId = InsertarPersona(
            "N", "C", "0901020305", "Andrés", "Cordero", null,
            "CONFORME", coincidenciaListas: false, incluirConsultas: true);

        var almacen = new AlmacenArchivoDigitalLocal(Path.Combine(CarpetaTemporal, "archivos_ca4"));
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioAdmitirSocio(reloj, almacen);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var rechazoJuridica = await servicio.AdmitirParaServicio(CrearComandoBase(personaJuridicaId, escenario), ct);
            Assert.True(rechazoJuridica.EsFallo);
            Assert.Equal(CodigosError.Per001, rechazoJuridica.Error.Codigo);
            Assert.DoesNotContain("SQLite", rechazoJuridica.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

            // Admite a la persona natural para probar los disparadores reales de per_verificacion_vinculo y per_socio_estado_hist.
            var admisionValida = await servicio.AdmitirParaServicio(CrearComandoBase(personaNaturalId, escenario), ct);
            Assert.True(admisionValida.Exito, admisionValida.Error?.Mensaje ?? string.Empty);

            var traductor = new TraductorErrores();
            SesionDePrueba = sesion.SesionUsuarioId;
            using var cn = AbrirConexion();

            // 1. Disparador trg_per_socio__persona_natural (E-PER-001)
            var exPersonaNatural = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    """
                    INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
                    VALUES (@socioId, @personaId, 'SOC-999999', '2026-11-26', 'ACTIVO', 0);
                    """,
                    new { socioId = Guid.CreateVersion7().ToString("D"), personaId = personaJuridicaId.ToString("D") }));
            var errPer001 = traductor.Traducir(exPersonaNatural);
            Assert.Equal(CodigosError.Per001, errPer001.Codigo);
            Assert.Equal(TipoError.Funcional, errPer001.Tipo);
            Assert.DoesNotContain("SQLite", errPer001.Mensaje, StringComparison.OrdinalIgnoreCase);

            // 2. Disparadores no_delete (E-DAT-001) y solo_insercion (E-DAT-002) en per_verificacion_vinculo y per_socio_estado_hist
            var verifId = admisionValida.Datos!.VerificacionVinculo.VerificacionVinculoId.ToString("D");
            var histId = admisionValida.Datos!.HistId.ToString("D");

            var exDelVerif = Assert.Throws<SqliteException>(() =>
                cn.Execute("DELETE FROM per_verificacion_vinculo WHERE verificacion_vinculo_id = @id;", new { id = verifId }));
            Assert.Equal(CodigosError.Dat001, traductor.Traducir(exDelVerif).Codigo);

            var exUpdVerif = Assert.Throws<SqliteException>(() =>
                cn.Execute("UPDATE per_verificacion_vinculo SET evidencia = 'alterada' WHERE verificacion_vinculo_id = @id;", new { id = verifId }));
            Assert.Equal(CodigosError.Dat002, traductor.Traducir(exUpdVerif).Codigo);

            var exDelHist = Assert.Throws<SqliteException>(() =>
                cn.Execute("DELETE FROM per_socio_estado_hist WHERE hist_id = @id;", new { id = histId }));
            Assert.Equal(CodigosError.Dat001, traductor.Traducir(exDelHist).Codigo);

            var exUpdHist = Assert.Throws<SqliteException>(() =>
                cn.Execute("UPDATE per_socio_estado_hist SET causa = 'RETIRO' WHERE hist_id = @id;", new { id = histId }));
            Assert.Equal(CodigosError.Dat002, traductor.Traducir(exUpdHist).Codigo);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-41/CA-1")]
    [Trait("Criterio", "SCRUM-41/CA-5")]
    [Trait("Criterio", "SCRUM-41/CA-6")]
    public async Task AdmitirSocio_RbacYResolucionYCorrelativoYGrpc_CumplenContratosDeSeguridadYPersistencia()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var escenario = PrepararEscenario(hashClave, otorgarPermisoSecretario: false, tipoEntidad: "AHORRO", tipoVinculo: "BARRIAL");
        OtorgarPermisoARol(RolCajeroId);

        var personaId = InsertarPersona("N", "C", "0901020305", "Camila", "Herrera", null, "CONFORME", false, true);
        var carpetaAlmacen = Path.Combine(CarpetaTemporal, "archivos_rbac_grpc");
        var almacen = new AlmacenArchivoDigitalLocal(carpetaAlmacen);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioAdmitirSocio(reloj, almacen);

        // 1. Sin sesión -> E-SEG-SESION
        var sinSesion = await servicio.AdmitirParaServicio(CrearComandoBase(personaId, escenario), ct);
        Assert.Equal("E-SEG-SESION", sinSesion.Error?.Codigo);

        // 2. Secretario sin permiso -> E-SEG-PERMISO-DENEGADO
        var sesionSecSinPermiso = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesionSecSinPermiso.UsuarioId, sesionSecSinPermiso.NombreUsuario, sesionSecSinPermiso.SesionUsuarioId, sesionSecSinPermiso.Roles))
        {
            var denegado = await servicio.AdmitirParaServicio(CrearComandoBase(personaId, escenario), ct);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", denegado.Error?.Codigo);
        }

        // 3. Cajero aunque tenga el permiso -> E-SEG-PERMISO-DENEGADO
        var sesionCajero = await IniciarSesionAsync(servicioLogin, "cajero.socios", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesionCajero.UsuarioId, sesionCajero.NombreUsuario, sesionCajero.SesionUsuarioId, sesionCajero.Roles))
        {
            var denegadoCajero = await servicio.AdmitirParaServicio(CrearComandoBase(personaId, escenario), ct);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", denegadoCajero.Error?.Codigo);
        }

        // 4. Secretario autorizado + resolución inválida + gRPC exitoso (resolviendo dignatario y vínculo vigentes automáticamente)
        OtorgarPermisoARol(RolSecretarioId);
        var sesionSec = await IniciarSesionAsync(servicioLogin, "secretario.socios", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesionSec.UsuarioId, sesionSec.NombreUsuario, sesionSec.SesionUsuarioId, sesionSec.Roles))
        {
            var resControl = await servicio.AdmitirParaServicio(
                CrearComandoBase(personaId, escenario) with { ResolucionId = escenario.ResolucionControlId },
                ct);
            Assert.Equal("E-PER-RESOLUCION-ORGANO", resControl.Error?.Codigo);

            var grpc = new SociosGrpc(
                CrearServicioConsentimientos(reloj, almacen),
                CrearServicioRegistrarPersona(reloj, almacen),
                servicio);
            var reqGrpc = CrearSolicitudAdmitirGrpc(Guid.CreateVersion7(), personaId, escenario.ResolucionDirectivoId);
            var respGrpc = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.AdmitirSocio), reqGrpc, new ContextoLlamadaGrpcPrueba(ct));

            Assert.True((bool)ObtenerPropiedad(respGrpc, "Exito")!, ObtenerMensajeErrorContrato(respGrpc));
            var socioMsg = ObtenerPropiedad(respGrpc, "Socio")!;
            Assert.Equal("SOC-000002", ObtenerPropiedad(socioMsg, "NumeroSocio"));
            Assert.Equal("ACTIVO", ObtenerPropiedad(socioMsg, "Estado"));
            var verifMsg = ObtenerPropiedad(socioMsg, "VerificacionVinculo")!;
            Assert.Equal("BARRIAL", ObtenerPropiedad(verifMsg, "TipoVinculo"));

            // 5. Segunda admisión de la misma persona falla por socio duplicado
            var duplicado = await servicio.AdmitirParaServicio(CrearComandoBase(personaId, escenario), ct);
            Assert.Equal("E-PER-SOCIO-DUPLICADO", duplicado.Error?.Codigo);
        }

        // 6. DI completo desde RegistroServicios resuelve SociosGrpc con ServicioAdmitirSocio
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IHostEnvironment>(new EntornoDesarrolloPrueba());
        using var cfg = new ConfigurationManager();
        cfg["Datos:RutaBase"] = RutaBase;
        cfg["Datos:Proteccion"] = "Ninguna";
        cfg["AlmacenArchivos:Directorio"] = carpetaAlmacen;
        var modulos = RegistroServicios.Registrar(servicios, cfg);
        Assert.Contains(modulos, modulo => modulo is ModuloSocios);
        var fabricaDi = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabricaDi.VerificarArranque().Estado);
        servicios.AddSingleton(fabricaDi);
        await using var sp = servicios.BuildServiceProvider();
        await using var scope = sp.CreateAsyncScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ServicioAdmitirSocio>());

        VerificarCadenaBitacoraIntegra();
    }

    private static AdmitirSocioComando CrearComandoBase(Guid personaId, EscenarioPrueba escenario)
    {
        var bytesSolicitud = Encoding.UTF8.GetBytes("%PDF-1.4\nSolicitud firmada.\n");
        var bytesEvidencia = Encoding.UTF8.GetBytes("%PDF-1.4\nEvidencia vinculo.\n");
        return new AdmitirSocioComando(
            Guid.CreateVersion7(),
            personaId,
            new ArchivoAdmisionEntrada("solicitud.pdf", "CONFIDENCIAL", bytesSolicitud, PoliticaRetencionId),
            new ArchivoAdmisionEntrada("evidencia.pdf", "CONFIDENCIAL", bytesEvidencia, PoliticaRetencionId),
            escenario.ResolucionDirectivoId,
            escenario.VinculoId,
            escenario.DignatarioVigenteId,
            "Respaldo documental de vínculo común",
            FechaOperativaSemilla);
    }

    private EscenarioPrueba PrepararEscenario(
        string hashClave,
        bool otorgarPermisoSecretario,
        string tipoEntidad,
        string? tipoVinculo)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var institucionId = Guid.CreateVersion7();
        var organoDirectivoId = Guid.CreateVersion7();
        var organoControlId = Guid.CreateVersion7();
        var sesionDirId = Guid.CreateVersion7();
        var sesionCtrlId = Guid.CreateVersion7();
        var resolucionDirectivoId = Guid.CreateVersion7();
        var resolucionControlId = Guid.CreateVersion7();
        var personaSecretarioId = Guid.CreateVersion7();
        var personaCajeroId = Guid.CreateVersion7();
        var usuarioSecretarioId = Guid.CreateVersion7();
        var usuarioCajeroId = Guid.CreateVersion7();
        var socioFundadorId = Guid.CreateVersion7();
        var dignatarioId = Guid.CreateVersion7();
        Guid? vinculoId = tipoVinculo is null ? null : Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
            ) VALUES (
                @institucionId, '0990001122001', 'Caja de Prueba SCRUM-41', @tipoEntidad, 'SEPS-2026-001', '2026-01-10',
                'ACTIVA', 'REGULARIZADA', '2026-12-31', '0991234567', 'caja@ejemplo.ec'
            );

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSecretarioId, 'N', 'C', '0102030429', 'Mateo', 'Secretario', NULL,
                '1990-01-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 110000, 0, '2026-11-20T10:00:00.000Z'
            ), (
                @personaCajeroId, 'N', 'C', '0102030437', 'Diego', 'Cajero', NULL,
                '1991-03-11', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-20T10:00:00.000Z'
            );

            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioSecretarioId, @personaSecretarioId, 'secretario.socios', @hashClave, 0, 'ACTIVO', '2026-01-01'
            ), (
                @usuarioCajeroId, @personaCajeroId, 'cajero.socios', @hashClave, 0, 'ACTIVO', '2026-01-01'
            );

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioSecretarioId, @rolSecretarioId, '2026-01-01', NULL, @sistemaId),
                   (@usuarioCajeroId, @rolCajeroId, '2026-01-01', NULL, @sistemaId);

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioFundadorId, @personaSecretarioId, 'SOC-000001', '2026-01-15', 'ACTIVO', 1);

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoDirectivoId, 'DIRECTIVO', 0, 'SOCIOS'),
                   (@organoControlId, 'CONTROL', 0, 'SOCIOS');

            INSERT INTO gob_dignatario (dignatario_id, organo_id, socio_id, cargo, calidad, posesion)
            VALUES (@dignatarioId, @organoDirectivoId, @socioFundadorId, 'SECRETARIO', 'PRINCIPAL', '2026-01-15');

            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, fin,
                socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesionDirId, @organoDirectivoId, 'ORDINARIA', 'PRESENCIAL',
                '2026-11-25T14:00:00.000Z', '2026-11-25T16:00:00.000Z', 5, 4, 1, 1
            ), (
                @sesionCtrlId, @organoControlId, 'ORDINARIA', 'PRESENCIAL',
                '2026-11-25T14:00:00.000Z', '2026-11-25T16:00:00.000Z', 3, 3, 1, 1
            );

            INSERT INTO gob_resolucion_organo (
                resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto
            ) VALUES (
                @resolucionDirectivoId, @sesionDirId, 'RES-DIR-2026-01', 'OTRA',
                'Aprobar admisión de nuevos socios.', 4, 0, 0, 0
            ), (
                @resolucionControlId, @sesionCtrlId, 'RES-CTR-2026-01', 'OTRA',
                'Resolución de control no válida para admisión.', 3, 0, 0, 0
            );
            """,
            new
            {
                institucionId = institucionId.ToString("D"),
                tipoEntidad,
                personaSecretarioId = personaSecretarioId.ToString("D"),
                personaCajeroId = personaCajeroId.ToString("D"),
                usuarioSecretarioId = usuarioSecretarioId.ToString("D"),
                usuarioCajeroId = usuarioCajeroId.ToString("D"),
                hashClave,
                rolSecretarioId = RolSecretarioId.ToString("D"),
                rolCajeroId = RolCajeroId.ToString("D"),
                sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
                socioFundadorId = socioFundadorId.ToString("D"),
                organoDirectivoId = organoDirectivoId.ToString("D"),
                organoControlId = organoControlId.ToString("D"),
                dignatarioId = dignatarioId.ToString("D"),
                sesionDirId = sesionDirId.ToString("D"),
                sesionCtrlId = sesionCtrlId.ToString("D"),
                resolucionDirectivoId = resolucionDirectivoId.ToString("D"),
                resolucionControlId = resolucionControlId.ToString("D"),
            },
            tx);

        if (vinculoId is { } vid)
        {
            cn.Execute(
                """
                INSERT INTO reg_vinculo_comun (vinculo_id, institucion_id, tipo, entidad_referencia, documento_legal, vigente_desde)
                VALUES (@vinculoId, @institucionId, @tipoVinculo, 'Comunidad o gremio habilitado', 'Estatuto Social Art. 5', '2026-01-01');
                """,
                new
                {
                    vinculoId = vid.ToString("D"),
                    institucionId = institucionId.ToString("D"),
                    tipoVinculo,
                },
                tx);
        }

        if (otorgarPermisoSecretario)
        {
            cn.Execute(
                "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new { rolId = RolSecretarioId.ToString("D"), permiso = ServicioAdmitirSocio.PermisoAdmitirSocio },
                tx);
        }

        tx.Commit();
        return new EscenarioPrueba(institucionId, vinculoId, dignatarioId, resolucionDirectivoId, resolucionControlId);
    }

    private Guid InsertarPersona(
        string tipoPersona,
        string tipoIdentificacion,
        string identificacion,
        string nombres,
        string? apellidos,
        string? razonSocial,
        string? diligenciaResultado,
        bool coincidenciaListas,
        bool incluirConsultas)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, @tipoPersona, @tipoIdentificacion, @identificacion, @nombres, @apellidos, @razonSocial,
                '1990-05-14', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-20T10:00:00.000Z'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                tipoPersona,
                tipoIdentificacion,
                identificacion,
                nombres,
                apellidos,
                razonSocial,
            },
            tx);

        if (incluirConsultas)
        {
            var listaId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO pla_lista_control (lista_id, fuente, fecha_version)
                VALUES (@listaId, 'ONU', '2026-11-01');

                INSERT INTO pla_consulta_lista (
                    consulta_lista_id, persona_id, lista_id, fecha_lista, fecha_consulta, coincidencia, responsable_id
                ) VALUES (
                    @consultaId, @personaId, @listaId, '2026-11-01', '2026-11-25T10:00:00.000Z', @coincidencia, @sistemaId
                );
                """,
                new
                {
                    listaId = listaId.ToString("D"),
                    consultaId = Guid.CreateVersion7().ToString("D"),
                    personaId = personaId.ToString("D"),
                    coincidencia = coincidenciaListas ? 1L : 0L,
                    sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);
        }

        if (diligenciaResultado is not null)
        {
            var contraparteId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO pla_contraparte (
                    contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual,
                    frecuencia_actualizacion_meses, ultima_actualizacion, desde
                ) VALUES (
                    @contraparteId, @personaId, 'SOCIO', 'BAJO', 12, '2026-11-25', '2026-11-25'
                );

                INSERT INTO pla_debida_diligencia (
                    dd_id, contraparte_id, tipo, etapa, fecha_limite_verificacion,
                    bloquea_operaciones, disparador, medidas, fecha, resultado, analista_id
                ) VALUES (
                    @ddId, @contraparteId, 'SIMPLIFICADA', 'VERIFICACION', '2026-12-02',
                    @bloquea, 'VINCULACION', 'Verificación de identidad', '2026-11-25', @resultado, @sistemaId
                );
                """,
                new
                {
                    contraparteId = contraparteId.ToString("D"),
                    ddId = Guid.CreateVersion7().ToString("D"),
                    personaId = personaId.ToString("D"),
                    bloquea = coincidenciaListas ? 1L : 0L,
                    resultado = diligenciaResultado,
                    sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);
        }

        tx.Commit();
        return personaId;
    }

    private void OtorgarPermisoARol(Guid rolId)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
            new { rolId = rolId.ToString("D"), permiso = ServicioAdmitirSocio.PermisoAdmitirSocio },
            tx);
        tx.Commit();
    }

    private long ContarFilas(string expresion)
    {
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<long>($"SELECT COUNT(*) FROM {expresion};");
    }

    private void VerificarCadenaBitacoraIntegra()
    {
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private static async Task<SesionIniciada> IniciarSesionAsync(
        ServicioIniciarSesion servicioLogin,
        string nombreUsuario,
        string contrasenia,
        CancellationToken ct)
    {
        var login = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), nombreUsuario, contrasenia, "127.0.0.1", "Estacion-Secretaria"),
            ct);
        Assert.True(login.EsExito, login.EsFallo ? login.Error.Mensaje : string.Empty);
        return login.Valor;
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioIniciarSesion CrearServicioIniciarSesion(TimeProvider reloj, DerivadorClaves derivador)
    {
        var fabrica = CrearFabrica();
        return new ServicioIniciarSesion(
            new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);
    }

    private ServicioAdmitirSocio CrearServicioAdmitirSocio(TimeProvider reloj, IAlmacenArchivoDigital? almacen)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var consentimientos = new ConsentimientoDatosRepositorio();
        return new ServicioAdmitirSocio(
            new EjecutorComandoIdempotente(uow, traductor),
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultas),
            new PersonaRepositorio(consentimientos),
            new SocioRepositorio(),
            new ArchivoDigitalRepositorio(),
            almacen,
            new ParametrosVigentes(consultas),
            reloj);
    }

    private ServicioRegistrarPersona CrearServicioRegistrarPersona(TimeProvider reloj, IAlmacenArchivoDigital? almacen)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var consentimientos = new ConsentimientoDatosRepositorio();
        return new ServicioRegistrarPersona(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new PersonaRepositorio(consentimientos),
            new ArchivoDigitalRepositorio(),
            consentimientos,
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            reloj,
            almacen);
    }

    private ServicioRegistrarConsentimientoDeDatos CrearServicioConsentimientos(TimeProvider reloj, IAlmacenArchivoDigital? almacen)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var consentimientos = new ConsentimientoDatosRepositorio();
        return new ServicioRegistrarConsentimientoDeDatos(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new PersonaRepositorio(consentimientos),
            consentimientos,
            new ArchivoDigitalRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            reloj,
            almacen);
    }

    private sealed record EscenarioPrueba(
        Guid InstitucionId,
        Guid? VinculoId,
        Guid DignatarioVigenteId,
        Guid ResolucionDirectivoId,
        Guid ResolucionControlId);

    private sealed class ContextoLlamadaGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.d3.v1.ServicioSocios/AdmitirSocio";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1:5001";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new(null, new Dictionary<string, List<AuthProperty>>());
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private static readonly Assembly EnsambladoContratos = Assembly.Load("SICAFIN.Contratos");
    private static readonly Assembly EnsambladoProtobuf = typeof(ServerCallContext).Assembly.GetReferencedAssemblies()
        .Select(Assembly.Load)
        .FirstOrDefault(a => a.GetName().Name == "Google.Protobuf")
        ?? Assembly.Load("Google.Protobuf");

    private static object CrearMensajeContrato(string nombreCompleto)
    {
        var tipo = EnsambladoContratos.GetType(nombreCompleto, throwOnError: true)!;
        return Activator.CreateInstance(tipo)!;
    }

    private static object CrearComandoIdContrato(Guid id)
    {
        var cmd = CrearMensajeContrato("SICAFIN.Contratos.Comun.ComandoId");
        FijarPropiedad(cmd, "Valor", id.ToString("D"));
        return cmd;
    }

    private static object CrearByteStringContrato(byte[] bytes)
    {
        var tipo = EnsambladoProtobuf.GetType("Google.Protobuf.ByteString", throwOnError: true)!;
        var metodo = tipo.GetMethod("CopyFrom", [typeof(byte[])])!;
        return metodo.Invoke(null, [bytes])!;
    }

    private static object CrearSolicitudAdmitirGrpc(Guid comandoId, Guid personaId, Guid resolucionId)
    {
        var solBytes = Encoding.UTF8.GetBytes("%PDF-1.4\nSolicitud gRPC.\n");
        var evBytes = Encoding.UTF8.GetBytes("%PDF-1.4\nEvidencia gRPC.\n");

        var solicitud = CrearMensajeContrato("SICAFIN.Contratos.D3.ArchivoRespaldoSolicitud");
        FijarPropiedad(solicitud, "Nombre", "solicitud-grpc.pdf");
        FijarPropiedad(solicitud, "TipoDocumental", "FORMULARIO");
        FijarPropiedad(solicitud, "Clasificacion", "CONFIDENCIAL");
        FijarPropiedad(solicitud, "Huella", Convert.ToHexStringLower(SHA256.HashData(solBytes)));
        FijarPropiedad(solicitud, "TamanoBytes", solBytes.LongLength);
        FijarPropiedad(solicitud, "PoliticaRetencionId", PoliticaRetencionId.ToString("D"));
        FijarPropiedad(solicitud, "Contenido", CrearByteStringContrato(solBytes));

        var evidencia = CrearMensajeContrato("SICAFIN.Contratos.D3.ArchivoRespaldoSolicitud");
        FijarPropiedad(evidencia, "Nombre", "evidencia-grpc.pdf");
        FijarPropiedad(evidencia, "TipoDocumental", "EVIDENCIA");
        FijarPropiedad(evidencia, "Clasificacion", "CONFIDENCIAL");
        FijarPropiedad(evidencia, "Huella", Convert.ToHexStringLower(SHA256.HashData(evBytes)));
        FijarPropiedad(evidencia, "TamanoBytes", evBytes.LongLength);
        FijarPropiedad(evidencia, "PoliticaRetencionId", PoliticaRetencionId.ToString("D"));
        FijarPropiedad(evidencia, "Contenido", CrearByteStringContrato(evBytes));

        var req = CrearMensajeContrato("SICAFIN.Contratos.D3.AdmitirSocioSolicitud");
        FijarPropiedad(req, "ComandoId", CrearComandoIdContrato(comandoId));
        FijarPropiedad(req, "PersonaId", personaId.ToString("D"));
        FijarPropiedad(req, "Solicitud", solicitud);
        FijarPropiedad(req, "Evidencia", evidencia);
        FijarPropiedad(req, "ResolucionId", resolucionId.ToString("D"));
        FijarPropiedad(req, "DescripcionEvidencia", "Respaldo de residencia en el barrio");
        return req;
    }

    private static void FijarPropiedad(object instancia, string propiedad, object? valor) =>
        instancia.GetType().GetProperty(propiedad)!.SetValue(instancia, valor);

    private static object? ObtenerPropiedad(object instancia, string propiedad) =>
        instancia.GetType().GetProperty(propiedad)!.GetValue(instancia);

    private static string? ObtenerCodigoErrorContrato(object respuesta)
    {
        var error = ObtenerPropiedad(respuesta, "Error");
        return error is null ? null : (string?)ObtenerPropiedad(error, "Codigo");
    }

    private static string ObtenerMensajeErrorContrato(object respuesta)
    {
        var error = ObtenerPropiedad(respuesta, "Error");
        return error is null ? string.Empty : (string?)ObtenerPropiedad(error, "Mensaje") ?? string.Empty;
    }

    private static async Task<object> InvocarGrpcAsync(
        SociosGrpc grpc,
        string nombreMetodo,
        object solicitud,
        ServerCallContext contexto)
    {
        var metodo = typeof(SociosGrpc).GetMethod(nombreMetodo)!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, contexto])!;
        return await tarea;
    }

    private sealed class EntornoDesarrolloPrueba : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "SICAFIN.Pruebas";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
