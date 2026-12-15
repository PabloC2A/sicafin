using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Socios;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-76")]
public sealed class ServicioDarDeBajaSocioPruebas : BaseDePrueba
{
    private static readonly Guid RolSecretarioId = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid PoliticaRetencionId = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");
    private static readonly Guid SegmentoConsumoId = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-76/CA-1")]
    [Trait("Criterio", "SCRUM-76/CA-5")]
    [Trait("Criterio", "SCRUM-76/CA-6")]
    public async Task DarDeBajaSocio_RetiroExclusionYFallecimientoEIdempotencia_ActualizaEstadoHistorialYAlertaMinimo()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var escenario = PrepararEscenario(hashClave, otorgarPermisoSecretario: true, reglaSocioGarante: "RECHAZAR_BAJA");
        var socioRetiroId = InsertarSocioActivo("0901020305", "SOC-000002", "Gabriela", "Salazar");
        var socioExclusionId = InsertarSocioActivo("0901020313", "SOC-000003", "Marcos", "Paredes");
        var socioFallecidoId = InsertarSocioActivo("0901020321", "SOC-000004", "Elena", "Cardenas");

        var carpetaAlmacen = Path.Combine(CarpetaTemporal, "archivos_baja_ca1");
        var almacen = new AlmacenArchivoDigitalLocal(carpetaAlmacen);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioDarDeBajaSocio(reloj, almacen);

        var bytesSolicitud = Encoding.UTF8.GetBytes("%PDF-1.4\nSolicitud de retiro voluntario.\n");
        var huellaSol = Convert.ToHexStringLower(SHA256.HashData(bytesSolicitud));
        var bytesActa = Encoding.UTF8.GetBytes("%PDF-1.4\nActa de defuncion certificada.\n");

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.baja", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            // 1. Retiro voluntario con solicitud firmada.
            var cmdRetiro = new DarDeBajaSocioComando(
                Guid.CreateVersion7(),
                socioRetiroId,
                "RETIRO",
                FechaOperativaSemilla.AddDays(-1),
                "Retiro voluntario",
                ResolucionId: null,
                ArchivoRespaldoId: null,
                new ArchivoAdmisionEntrada("solicitud-retiro.pdf", "CONFIDENCIAL", bytesSolicitud, PoliticaRetencionId, huellaSol, bytesSolicitud.LongLength, TipoDocumental: "FORMULARIO"));

            var resRetiro = await servicio.DarDeBajaParaServicio(cmdRetiro, ct);
            Assert.True(resRetiro.Exito, resRetiro.EsFallo ? resRetiro.Error.Mensaje : string.Empty);

            var bajaRetiro = resRetiro.Datos!;
            Assert.Equal("ACTIVO", bajaRetiro.EstadoAnterior);
            Assert.Equal("RETIRADO", bajaRetiro.EstadoNuevo);
            Assert.Equal("RETIRO", bajaRetiro.Causa);
            Assert.Equal(FechaOperativaSemilla, bajaRetiro.FechaSalida);
            Assert.True(bajaRetiro.LiquidacionPendiente);
            Assert.NotNull(bajaRetiro.ArchivoRespaldoId);
            Assert.True(bajaRetiro.AlertaMinimoSocios);
            Assert.Equal(10L, bajaRetiro.MinimoSociosNormativo);
            Assert.Contains("SEPS", bajaRetiro.MensajeAlertaMinimoSocios, StringComparison.Ordinal);

            // comando repetido con mismo ComandoId devuelve el mismo resultado y no duplica filas.
            var reenvio = await servicio.DarDeBajaParaServicio(cmdRetiro, ct);
            Assert.True(reenvio.Exito, reenvio.EsFallo ? reenvio.Error.Mensaje : string.Empty);
            Assert.Equal(bajaRetiro.HistId, reenvio.Datos!.HistId);
            Assert.Equal(bajaRetiro.ArchivoRespaldoId, reenvio.Datos.ArchivoRespaldoId);

            // mismo ComandoId con carga distinta rechaza con conflicto de idempotencia.
            var conflicto = await servicio.DarDeBajaParaServicio(
                cmdRetiro with { MotivoSalida = "Motivo alterado" },
                ct);
            Assert.True(conflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

            // 2. Exclusión con resolución del órgano directivo.
            var resExclusion = await servicio.DarDeBaja(
                new DarDeBajaSocioComando(
                    Guid.CreateVersion7(),
                    socioExclusionId,
                    "EXCLUSION",
                    FechaOperativaSemilla,
                    "Incumplimiento estatuto",
                    escenario.ResolucionDirectivoId),
                ct);
            Assert.True(resExclusion.EsExito, resExclusion.EsFallo ? resExclusion.Error.Mensaje : string.Empty);
            Assert.Equal("EXCLUIDO", resExclusion.Valor.EstadoNuevo);
            Assert.Equal("EXCLUSION", resExclusion.Valor.Causa);
            Assert.Equal(escenario.ResolucionDirectivoId, resExclusion.Valor.ResolucionId);
            Assert.True(resExclusion.Valor.LiquidacionPendiente);

            // 3. Fallecimiento con acta de defunción vía gRPC (sin using SICAFIN.Contratos).
            var grpc = new SociosGrpc(
                CrearServicioConsentimientos(reloj, almacen),
                CrearServicioRegistrarPersona(reloj, almacen),
                servicioDarDeBajaSocio: servicio);
            var reqGrpc = CrearSolicitudBajaGrpc(
                Guid.CreateVersion7(),
                socioFallecidoId,
                "FALLECIMIENTO",
                bytesActa,
                "ACTA");
            var respGrpc = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.DarDeBajaSocio), reqGrpc, new ContextoLlamadaGrpcPrueba(ct));
            Assert.True((bool)ObtenerPropiedad(respGrpc, "Exito")!, ObtenerMensajeErrorContrato(respGrpc));
            var resumenGrpc = ObtenerPropiedad(respGrpc, "Baja")!;
            Assert.Equal("FALLECIDO", (string?)ObtenerPropiedad(resumenGrpc, "EstadoNuevo"));
            Assert.Equal("FALLECIMIENTO", (string?)ObtenerPropiedad(resumenGrpc, "Causa"));
            Assert.True((bool)ObtenerPropiedad(resumenGrpc, "LiquidacionPendiente")!);
        }

        Assert.Equal(1L, ContarFilas($"per_socio WHERE socio_id = '{socioRetiroId:D}' AND estado = 'RETIRADO'"));
        Assert.Equal(1L, ContarFilas($"per_socio WHERE socio_id = '{socioExclusionId:D}' AND estado = 'EXCLUIDO'"));
        Assert.Equal(1L, ContarFilas($"per_socio WHERE socio_id = '{socioFallecidoId:D}' AND estado = 'FALLECIDO'"));
        Assert.Equal(1L, ContarFilas($"per_socio_estado_hist WHERE socio_id = '{socioRetiroId:D}' AND causa = 'RETIRO'"));
        Assert.Equal(1L, ContarFilas($"per_socio_estado_hist WHERE socio_id = '{socioExclusionId:D}' AND causa = 'EXCLUSION'"));
        Assert.Equal(1L, ContarFilas($"per_socio_estado_hist WHERE socio_id = '{socioFallecidoId:D}' AND causa = 'FALLECIMIENTO'"));
        Assert.Equal(0L, ContarFilas("per_liquidacion_haberes"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-76/CA-2")]
    [Trait("Criterio", "SCRUM-76/CA-6")]
    public async Task DarDeBajaSocio_DignatarioEnFunciones_PideCesarAntesYNoModificaEstado()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var escenario = PrepararEscenario(hashClave, otorgarPermisoSecretario: true, reglaSocioGarante: "RECHAZAR_BAJA");
        var almacen = new AlmacenArchivoDigitalLocal(Path.Combine(CarpetaTemporal, "archivos_baja_ca2"));
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioDarDeBajaSocio(reloj, almacen);

        var bytesSolicitud = Encoding.UTF8.GetBytes("%PDF-1.4\nSolicitud retiro dignatario.\n");
        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.baja", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var resp = await servicio.DarDeBajaParaServicio(
                new DarDeBajaSocioComando(
                    Guid.CreateVersion7(),
                    escenario.SocioDignatarioVigenteId,
                    "RETIRO",
                    FechaOperativaSemilla,
                    "Retiro",
                    DocumentoRespaldo: new ArchivoAdmisionEntrada(
                        "sol-dignatario.pdf",
                        "CONFIDENCIAL",
                        bytesSolicitud,
                        PoliticaRetencionId,
                        TipoDocumental: "FORMULARIO")),
                ct);

            Assert.True(resp.EsFallo);
            Assert.Equal("E-PER-DIGNATARIO-EN-FUNCIONES", resp.Error.Codigo);
            Assert.Contains("cese", resp.Error.Mensaje, StringComparison.Ordinal);
        }

        Assert.Equal(1L, ContarFilas($"per_socio WHERE socio_id = '{escenario.SocioDignatarioVigenteId:D}' AND estado = 'ACTIVO'"));
        Assert.Equal(0L, ContarFilas($"per_socio_estado_hist WHERE socio_id = '{escenario.SocioDignatarioVigenteId:D}' AND causa = 'RETIRO'"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-76/CA-3")]
    [Trait("Criterio", "SCRUM-76/CA-6")]
    public async Task DarDeBajaSocio_GaranteDeCreditoVigente_AplicaReglaInstitucionalRechazarORetenerAhorro()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var escenario = PrepararEscenario(hashClave, otorgarPermisoSecretario: true, reglaSocioGarante: "RECHAZAR_BAJA");
        var socioDeudorId = InsertarSocioActivo("0901020305", "SOC-000002", "Carlos", "Vera");
        var socioGaranteId = InsertarSocioActivo("0901020313", "SOC-000003", "Lucia", "Mendoza");
        InsertarCreditoVigenteConGarante(socioDeudorId, socioGaranteId, escenario.ResolucionDirectivoId);

        var almacen = new AlmacenArchivoDigitalLocal(Path.Combine(CarpetaTemporal, "archivos_baja_ca3"));
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioDarDeBajaSocio(reloj, almacen);

        var bytesSolicitud = Encoding.UTF8.GetBytes("%PDF-1.4\nSolicitud retiro garante.\n");
        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.baja", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            // 1. Con RECHAZAR_BAJA -> bloquea la baja e informa.
            var resBloqueado = await servicio.DarDeBajaParaServicio(
                new DarDeBajaSocioComando(
                    Guid.CreateVersion7(),
                    socioGaranteId,
                    "RETIRO",
                    FechaOperativaSemilla,
                    DocumentoRespaldo: new ArchivoAdmisionEntrada("sol-garante-1.pdf", "CONFIDENCIAL", bytesSolicitud, PoliticaRetencionId, TipoDocumental: "FORMULARIO")),
                ct);
            Assert.True(resBloqueado.EsFallo);
            Assert.Equal("E-PER-SOCIO-GARANTE-VIGENTE", resBloqueado.Error.Codigo);
            Assert.Contains("RECHAZAR_BAJA", resBloqueado.Error.Mensaje, StringComparison.Ordinal);

            // 2. Cambiar política institucional a RETENER_AHORRO -> permite baja e informa retención al liquidar haberes.
            ActualizarReglaSocioGarante(escenario.InstitucionId, "RETENER_AHORRO");

            var resRetener = await servicio.DarDeBajaParaServicio(
                new DarDeBajaSocioComando(
                    Guid.CreateVersion7(),
                    socioGaranteId,
                    "RETIRO",
                    FechaOperativaSemilla,
                    DocumentoRespaldo: new ArchivoAdmisionEntrada("sol-garante-2.pdf", "CONFIDENCIAL", bytesSolicitud, PoliticaRetencionId, TipoDocumental: "FORMULARIO")),
                ct);
            Assert.True(resRetener.Exito, resRetener.EsFallo ? resRetener.Error.Mensaje : string.Empty);
            Assert.Equal("RETIRADO", resRetener.Datos!.EstadoNuevo);
            Assert.True(resRetener.Datos.EsGaranteCreditoVigente);
            Assert.Equal(1, resRetener.Datos.CreditosGarantizadosVigentes);
            Assert.Equal("RETENER_AHORRO", resRetener.Datos.ReglaSocioGaranteAplicada);
            Assert.Contains("RETENER_AHORRO", resRetener.Datos.AvisoGarante, StringComparison.Ordinal);
            Assert.Contains("liquidar sus haberes", resRetener.Datos.AvisoGarante, StringComparison.Ordinal);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-76/CA-4")]
    [Trait("Criterio", "SCRUM-76/CA-6")]
    public async Task DarDeBajaSocio_DisparadoresYPermisoDenegado_DevuelvenCodigoFuncionalSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var escenario = PrepararEscenario(hashClave, otorgarPermisoSecretario: false, reglaSocioGarante: "RECHAZAR_BAJA");
        var socioId = InsertarSocioActivo("0901020305", "SOC-000002", "Diego", "Cevallos");

        var almacen = new AlmacenArchivoDigitalLocal(Path.Combine(CarpetaTemporal, "archivos_baja_ca4"));
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioDarDeBajaSocio(reloj, almacen);

        // Permiso denegado sin d3.dar_de_baja_socio.
        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.baja", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var sinPermiso = await servicio.DarDeBajaParaServicio(
                new DarDeBajaSocioComando(Guid.CreateVersion7(), socioId, "EXCLUSION", FechaOperativaSemilla, ResolucionId: escenario.ResolucionDirectivoId),
                ct);
            Assert.True(sinPermiso.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", sinPermiso.Error.Codigo);
        }

        // Disparadores de base traducidos con TraductorErrores (nunca texto SQL crudo):
        // 1. trg_per_socio__persona_natural -> E-PER-001
        // 2. trg_per_socio_estado_hist__solo_insercion -> E-DAT-002
        var traductor = new TraductorErrores();
        var personaJuridicaId = InsertarPersonaJuridica("0991234567001");
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            var exPer001 = Assert.Throws<SqliteException>(() => cn.Execute(
                """
                INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
                VALUES (@socioId, @personaId, 'SOC-999999', '2026-11-26', 'ACTIVO', 0);
                """,
                new { socioId = Guid.CreateVersion7().ToString("D"), personaId = personaJuridicaId.ToString("D") }));

            var errPer001 = traductor.Traducir(exPer001);
            Assert.Equal(CodigosError.Per001, errPer001.Codigo);
            Assert.DoesNotContain("SELECT", errPer001.Mensaje, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SQLite", errPer001.Mensaje, StringComparison.OrdinalIgnoreCase);

            var histId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                """
                INSERT INTO per_socio_estado_hist (
                    hist_id, socio_id, estado_anterior, estado_nuevo, causa, fecha_solicitud, fecha_efecto, resolucion_id
                ) VALUES (
                    @histId, @socioId, 'ACTIVO', 'ACTIVO', 'ADMISION', '2026-11-20', '2026-11-20', @resolucionId
                );
                """,
                new { histId, socioId = socioId.ToString("D"), resolucionId = escenario.ResolucionDirectivoId.ToString("D") });

            var exDat002 = Assert.Throws<SqliteException>(() => cn.Execute(
                "UPDATE per_socio_estado_hist SET causa = 'RETIRO' WHERE hist_id = @histId;",
                new { histId }));

            var errDat002 = traductor.Traducir(exDat002);
            Assert.Equal("E-DAT-002", errDat002.Codigo);
            Assert.DoesNotContain("UPDATE", errDat002.Mensaje, StringComparison.OrdinalIgnoreCase);
        }

        // Registro DI en ModuloSocios resuelve ServicioDarDeBajaSocio.
        var serviciosDi = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Datos:RutaBase"] = RutaBase })
            .Build();
        new ModuloSocios().RegistrarServicios(serviciosDi, config);
        Assert.Contains(serviciosDi, d => d.ServiceType == typeof(ServicioDarDeBajaSocio));

        VerificarCadenaBitacoraIntegra();
    }

    private EscenarioPrueba PrepararEscenario(
        string hashClave,
        bool otorgarPermisoSecretario,
        string reglaSocioGarante)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var institucionId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var personaFundadorId = Guid.CreateVersion7();
        var socioFundadorId = Guid.CreateVersion7();
        var organoDirectivoId = Guid.CreateVersion7();
        var dignatarioId = Guid.CreateVersion7();
        var sesionDirId = Guid.CreateVersion7();
        var resolucionDirectivoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion,
                seguro_depositos, telefono, correo_electronico, regla_socio_garante,
                exige_aprobacion_asiento, exige_testigo_arqueo
            ) VALUES (
                @institucionId, '1799001122001', 'Caja de Prueba Baja', 'AHORRO',
                'SEPS-IGT-2026-001', '2026-01-10', 'ACTIVA', 'REGULARIZADA', '2027-01-10',
                0, '0991234567', 'caja@ejemplo.ec', @reglaSocioGarante, 1, 1
            );

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaFundadorId, 'N', 'C', '1700000018', 'Rosa', 'Fundadora',
                '1985-03-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-01-15T10:00:00.000Z'
            );

            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaFundadorId, 'secretario.baja', @hashClave, 0, 'ACTIVO', '2026-01-01'
            );

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolSecretarioId, '2026-01-01', NULL, @sistemaId);

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioFundadorId, @personaFundadorId, 'SOC-000001', '2026-01-15', 'ACTIVO', 1);

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoDirectivoId, 'DIRECTIVO', 0, 'SOCIOS');

            INSERT INTO gob_dignatario (dignatario_id, organo_id, socio_id, cargo, calidad, posesion)
            VALUES (@dignatarioId, @organoDirectivoId, @socioFundadorId, 'SECRETARIO', 'PRINCIPAL', '2026-01-15');

            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, fin,
                socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesionDirId, @organoDirectivoId, 'ORDINARIA', 'PRESENCIAL',
                '2026-11-25T14:00:00.000Z', '2026-11-25T16:00:00.000Z', 5, 5, 1, 1
            );

            INSERT INTO gob_resolucion_organo (
                resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto
            ) VALUES (
                @resolucionDirectivoId, @sesionDirId, 'RES-DIR-2026-010', 'EXCLUSION',
                'Resolución de exclusión de socio por incumplimiento estatutario.', 5, 0, 0, 0
            );
            """,
            new
            {
                sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
                institucionId = institucionId.ToString("D"),
                reglaSocioGarante,
                usuarioId = usuarioId.ToString("D"),
                hashClave,
                rolSecretarioId = RolSecretarioId.ToString("D"),
                personaFundadorId = personaFundadorId.ToString("D"),
                socioFundadorId = socioFundadorId.ToString("D"),
                organoDirectivoId = organoDirectivoId.ToString("D"),
                dignatarioId = dignatarioId.ToString("D"),
                sesionDirId = sesionDirId.ToString("D"),
                resolucionDirectivoId = resolucionDirectivoId.ToString("D"),
            },
            tx);

        var rolAsignadoId = otorgarPermisoSecretario
            ? RolSecretarioId.ToString("D")
            : cn.QuerySingle<string>("SELECT rol_id FROM aud_rol WHERE nombre = 'CAJERO';", transaction: tx);

        cn.Execute(
            """
            UPDATE aud_usuario_rol SET rol_id = @rolAsignadoId WHERE usuario_id = @usuarioId;
            """,
            new { rolAsignadoId, usuarioId = usuarioId.ToString("D") },
            tx);

        if (otorgarPermisoSecretario)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new { rolId = RolSecretarioId.ToString("D"), permiso = ServicioDarDeBajaSocio.PermisoDarDeBajaSocio },
                tx);
        }

        tx.Commit();
        return new EscenarioPrueba(institucionId, socioFundadorId, resolucionDirectivoId);
    }

    private Guid InsertarSocioActivo(string cedula, string numeroSocio, string nombres, string apellidos)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, @nombres, @apellidos,
                '1990-05-14', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-20T10:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaId, @numeroSocio, '2026-11-20', 'ACTIVO', 0);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                nombres,
                apellidos,
                socioId = socioId.ToString("D"),
                numeroSocio,
            },
            tx);

        tx.Commit();
        return socioId;
    }

    private Guid InsertarPersonaJuridica(string ruc)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'J', 'R', @ruc, 'Empresa Prueba', 'Empresa Prueba S.A.',
                '2015-01-01', 'NO_APLICA', 'NO_APLICA', 'ECU', 'ECU', 'NO_APLICA',
                'EMPRESA', 'COMERCIO', 500000, 0, '2026-11-20T10:00:00.000Z'
            );
            """,
            new { personaId = personaId.ToString("D"), ruc },
            tx);

        tx.Commit();
        return personaId;
    }

    private void InsertarCreditoVigenteConGarante(Guid socioDeudorId, Guid socioGaranteId, Guid resolucionId)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var productoId = Guid.CreateVersion7();
        var manualId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var creditoId = Guid.CreateVersion7();
        var garanteId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
            INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
            INSERT OR IGNORE INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170150', '1701', 'Quito', 'URBANA');

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde)
            VALUES (@productoId, 'CREDITO', 'CRED-CONS-01', 'Crédito Consumo', 'EN_EVALUACION', 0, '2026-01-01');

            INSERT INTO cre_producto_credito (
                producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos
            ) VALUES (
                @productoId, @segmentoId, 'Crédito Consumo', 'FRANCES', 120000, 5000000, 36, 0, 1
            );

            INSERT INTO pla_manual_interno (manual_id, tipo) VALUES (@manualId, 'CREDITO');

            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucionId, '2026-01-01');

            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses, destino,
                capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
            ) VALUES (
                @solicitudId, @socioDeudorId, @productoId, @versionManualId, 100000, 12, 'Capital de trabajo',
                50000, 10000, 0, @resolucionId, 'APROBADA'
            );

            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
                periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, destino_financiero,
                actividad_destino, parroquia_destino_id, clase_garantia, fecha_concesion, fecha_vencimiento,
                tasa_nominal_anual, tasa_efectiva_anual, saldo_capital, estado_cartera, estado
            ) VALUES (
                @creditoId, 'OP-2026-0001', @solicitudId, @socioDeudorId, @productoId, 100000, 12,
                'MENSUAL', 'NUEVA', 'PROPIO', 'CONSUMO', 'PERSONAL',
                'SERVICIOS', '170150', 'GQ', '2026-11-20', '2027-11-20',
                120000, 126825, 100000, 'POR_VENCER', 'VIGENTE'
            );

            INSERT INTO cre_garante_credito (garante_id, credito_id, socio_garante_id, pct_bloqueo)
            VALUES (@garanteId, @creditoId, @socioGaranteId, 100000);
            """,
            new
            {
                productoId = productoId.ToString("D"),
                segmentoId = SegmentoConsumoId.ToString("D"),
                manualId = manualId.ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                solicitudId = solicitudId.ToString("D"),
                socioDeudorId = socioDeudorId.ToString("D"),
                creditoId = creditoId.ToString("D"),
                garanteId = garanteId.ToString("D"),
                socioGaranteId = socioGaranteId.ToString("D"),
            },
            tx);

        tx.Commit();
    }

    private void ActualizarReglaSocioGarante(Guid institucionId, string nuevaRegla)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            "UPDATE reg_institucion SET regla_socio_garante = @nuevaRegla WHERE institucion_id = @institucionId;",
            new { nuevaRegla, institucionId = institucionId.ToString("D") },
            tx);
        tx.Commit();
    }

    private long ContarFilas(string clausulaFromYWhere)
    {
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<long>($"SELECT COUNT(*) FROM {clausulaFromYWhere};");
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

    private ServicioIniciarSesion CrearServicioIniciarSesion(TimeProvider reloj, DerivadorClaves derivador)
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        return new ServicioIniciarSesion(
            new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);
    }

    private ServicioDarDeBajaSocio CrearServicioDarDeBajaSocio(TimeProvider reloj, IAlmacenArchivoDigital? almacen)
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        return new ServicioDarDeBajaSocio(
            new EjecutorComandoIdempotente(uow, traductor),
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultas),
            new SocioRepositorio(),
            new ArchivoDigitalRepositorio(),
            almacen,
            new ParametrosVigentes(consultas),
            reloj);
    }

    private ServicioRegistrarPersona CrearServicioRegistrarPersona(TimeProvider reloj, IAlmacenArchivoDigital? almacen)
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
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
        var fabrica = CrearFabricaOperativaConSesionActual();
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
        Guid SocioDignatarioVigenteId,
        Guid ResolucionDirectivoId);

    private sealed class ContextoLlamadaGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.socios.v1.ServicioSocios/DarDeBajaSocio";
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

    private static object CrearSolicitudBajaGrpc(
        Guid comandoId,
        Guid socioId,
        string causa,
        byte[] bytesDocumento,
        string tipoDocumental)
    {
        var doc = CrearMensajeContrato("SICAFIN.Contratos.Socios.ArchivoRespaldoSolicitud");
        FijarPropiedad(doc, "Nombre", "acta-defuncion.pdf");
        FijarPropiedad(doc, "TipoDocumental", tipoDocumental);
        FijarPropiedad(doc, "Clasificacion", "CONFIDENCIAL");
        FijarPropiedad(doc, "Huella", Convert.ToHexStringLower(SHA256.HashData(bytesDocumento)));
        FijarPropiedad(doc, "TamanoBytes", bytesDocumento.LongLength);
        FijarPropiedad(doc, "PoliticaRetencionId", PoliticaRetencionId.ToString("D"));
        FijarPropiedad(doc, "Contenido", CrearByteStringContrato(bytesDocumento));

        var req = CrearMensajeContrato("SICAFIN.Contratos.Socios.DarDeBajaSocioSolicitud");
        FijarPropiedad(req, "ComandoId", CrearComandoIdContrato(comandoId));
        FijarPropiedad(req, "SocioId", socioId.ToString("D"));
        FijarPropiedad(req, "Causa", causa);
        FijarPropiedad(req, "DocumentoRespaldo", doc);
        return req;
    }

    private static void FijarPropiedad(object instancia, string propiedad, object? valor) =>
        instancia.GetType().GetProperty(propiedad)!.SetValue(instancia, valor);

    private static object? ObtenerPropiedad(object instancia, string propiedad) =>
        instancia.GetType().GetProperty(propiedad)!.GetValue(instancia);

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
}
