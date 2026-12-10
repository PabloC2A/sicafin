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
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Gobierno;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Gobierno;
using SICAFIN.Servicio.Sesion;
using static SICAFIN.Pruebas.Regulacion.ServicioDefinirProductoDeAhorroPruebas;

namespace SICAFIN.Pruebas.Gobierno;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-106")]
public sealed class ServicioPosesionarDignatarioPruebas : BaseDePrueba
{
    private static readonly Guid IdRolSecretario = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdPoliticaContableDigital = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    [Trait("Criterio", "SCRUM-106/CA-8")]
    public async Task Posesionar_FlujoPrincipalConRequisitosYFeriado_PosesionaCalculaPlazoSepsYEmiteActa()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        SembrarFeriado(new DateOnly(2026, 11, 27), "Feriado local de prueba");
        var (servicio, _) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var verificaciones = ConstruirVerificacionesCompletas("G1", "VOCAL");
        var comando = new PosesionarDignatarioComando(
            Guid.CreateVersion7(),
            escenario.OrganoDirectivoId,
            escenario.SocioPrincipalId,
            "PRESIDENTE",
            "PRINCIPAL",
            FechaOperativaSemilla,
            FechaOperativaSemilla,
            CaucionCentavos: null,
            ResolucionEleccionId: escenario.ResolucionEleccionId,
            Verificaciones: verificaciones);

        var respuesta = await servicio.PosesionarParaServicio(comando, ct);
        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var datos = Assert.IsType<PosesionDignatarioDto>(respuesta.Datos);

        Assert.NotNull(datos.DignatarioId);
        Assert.Equal("PRESIDENTE", datos.Cargo);
        Assert.Equal("PRINCIPAL", datos.Calidad);
        Assert.Equal(FechaOperativaSemilla, datos.FechaPosesion);
        // Jueves 26/11 + 5 días término con viernes 27/11 feriado -> viernes 04/12.
        Assert.Equal(new DateOnly(2026, 12, 4), datos.FechaLimiteRegistroSeps);
        Assert.NotNull(datos.ActaPosesion);
        Assert.Contains("PRESIDENTE", datos.ActaPosesion.TextoActa, StringComparison.Ordinal);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM gob_dignatario WHERE dignatario_id = @id AND cese IS NULL;",
            new { id = datos.DignatarioId!.Value.ToString("D") }));
        Assert.Equal(verificaciones.Count, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM gob_verificacion_requisito WHERE dignatario_id = @id AND cumple = 1;",
            new { id = datos.DignatarioId!.Value.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    [Trait("Criterio", "SCRUM-106/CA-8")]
    public async Task Posesionar_RepresentanteLegalEnGrupo2_ExigeYRegistraCaucion()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        ReclasificarCajaAGrupo("G2", 25_000_000);
        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var verificaciones = ConstruirVerificacionesCompletas("G2", "REPRESENTANTE_LEGAL");

        var sinCaucion = new PosesionarDignatarioComando(
            Guid.CreateVersion7(),
            escenario.OrganoDirectivoId,
            escenario.SocioPrincipalId,
            "REPRESENTANTE_LEGAL",
            "PRINCIPAL",
            FechaOperativaSemilla,
            Verificaciones: verificaciones);

        VerificarRechazo(await servicio.PosesionarParaServicio(sinCaucion, ct), "E-GOB-CAUCION-REQUERIDA");
        VerificarSinDignatariosNiArchivos(almacenDir);

        var conCaucion = new PosesionarDignatarioComando(
            Guid.CreateVersion7(),
            escenario.OrganoDirectivoId,
            escenario.SocioPrincipalId,
            "REPRESENTANTE_LEGAL",
            "PRINCIPAL",
            FechaOperativaSemilla,
            CaucionCentavos: 1_500_000,
            Verificaciones: verificaciones);

        var ok = await servicio.PosesionarParaServicio(conCaucion, ct);
        Assert.True(ok.Exito, ok.Error?.Mensaje);
        Assert.Equal(1_500_000L, ok.Datos!.CaucionCentavos);

        using var cn = AbrirConexion();
        Assert.Equal(1_500_000L, cn.ExecuteScalar<long>(
            "SELECT caucion FROM gob_dignatario WHERE dignatario_id = @id;",
            new { id = ok.Datos.DignatarioId!.Value.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    public async Task Posesionar_SinParametroPlazoSepsVigente_RechazaConERegParametroNoVigente()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-25' WHERE codigo = 'PLAZO_REGISTRO_DIGNATARIO_SEPS';");
        }

        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var cmd = new PosesionarDignatarioComando(
            Guid.CreateVersion7(),
            escenario.OrganoGobiernoId,
            escenario.SocioPrincipalId,
            "REPRESENTANTE_ASAMBLEA",
            "PRINCIPAL",
            FechaOperativaSemilla);

        VerificarRechazo(await servicio.PosesionarParaServicio(cmd, ct), "E-REG-PARAMETRO-NO-VIGENTE");
        VerificarSinDignatariosNiArchivos(almacenDir);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-2")]
    [Trait("Criterio", "SCRUM-106/CA-8")]
    public async Task Cesar_DignatarioEnFuncionesYOficialCumplimiento_ActualizaCeseYSeparacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, _) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        // 1. Posesiona un dignatario regular y lo cesa por RENUNCIA.
        var posesionVocal = await servicio.PosesionarParaServicio(
            new PosesionarDignatarioComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                escenario.SocioPrincipalId,
                "VOCAL",
                "PRINCIPAL",
                FechaOperativaSemilla,
                Verificaciones: ConstruirVerificacionesCompletas("G1", "VOCAL")),
            ct);
        Assert.True(posesionVocal.Exito, posesionVocal.Error?.Mensaje);

        var ceseVocal = await servicio.CesarParaServicio(
            new CesarDignatarioComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                posesionVocal.Datos!.DignatarioId!.Value,
                FechaOperativaSemilla.AddDays(5),
                "RENUNCIA"),
            ct);
        Assert.True(ceseVocal.Exito, ceseVocal.Error?.Mensaje);
        Assert.Equal("RENUNCIA", ceseVocal.Datos!.MotivoCese);
        Assert.Null(ceseVocal.Datos.OficialCumplimientoSeparadoId);

        // Segundo cese debe rechazarse.
        VerificarRechazo(
            await servicio.CesarParaServicio(
                new CesarDignatarioComando(
                    Guid.CreateVersion7(),
                    escenario.OrganoDirectivoId,
                    posesionVocal.Datos.DignatarioId.Value,
                    FechaOperativaSemilla.AddDays(6),
                    "REMOCION"),
                ct),
            "E-GOB-DIGNATARIO-CESADO");

        // 2. Posesiona un Oficial de Cumplimiento socio y luego lo cesa -> separa también en pla_oficial_cumplimiento.
        var posesionOc = await servicio.PosesionarParaServicio(
            new PosesionarDignatarioComando(
                Guid.CreateVersion7(),
                escenario.OrganoCumplimientoId,
                escenario.SocioSecundarioId,
                "OFICIAL_CUMPLIMIENTO",
                "PRINCIPAL",
                FechaOperativaSemilla,
                OficialCumplimiento: new DesignacionOficialCumplimientoEntrada(
                    escenario.ResolucionEleccionId,
                    "INTERNO",
                    "TITULAR",
                    "SEPS-CAL-2026-100",
                    FechaOperativaSemilla,
                    "UAFE-100",
                    HorasCapacitacionPla: 12)),
            ct);
        Assert.True(posesionOc.Exito, posesionOc.Error?.Mensaje);

        var ceseOc = await servicio.CesarParaServicio(
            new CesarDignatarioComando(
                Guid.CreateVersion7(),
                escenario.OrganoCumplimientoId,
                posesionOc.Datos!.DignatarioId!.Value,
                FechaOperativaSemilla,
                "FIN_PERIODO"),
            ct);
        Assert.True(ceseOc.Exito, ceseOc.Error?.Mensaje);
        Assert.Equal(posesionOc.Datos.OficialCumplimientoId, ceseOc.Datos!.OficialCumplimientoSeparadoId);
        Assert.NotNull(ceseOc.Datos.FechaLimiteAvisoSalidaOc);
        Assert.NotNull(ceseOc.Datos.FechaLimiteDesignacionReemplazoOc);

        using var cn = AbrirConexion();
        Assert.Equal("FIN_PERIODO", cn.ExecuteScalar<string>(
            "SELECT motivo_cese FROM gob_dignatario WHERE dignatario_id = @id;",
            new { id = posesionOc.Datos.DignatarioId.Value.ToString("D") }));
        Assert.Equal(FechaOperativaSemilla.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), cn.ExecuteScalar<string>(
            "SELECT fecha_separacion FROM pla_oficial_cumplimiento WHERE oficial_id = @id;",
            new { id = posesionOc.Datos.OficialCumplimientoId!.Value.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-3")]
    [Trait("Criterio", "SCRUM-106/CA-8")]
    public async Task Posesionar_PrimeraEleccionDeOrganoRegistradoEnD43_PosesionaPrimerDignatario()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var servicioD43 = CrearServicioD43();
        var (servicioD41, _) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        // Organo de gobierno modalidad REPRESENTANTES creado en con su primera sesión.
        var organoNuevo = await servicioD43.RegistrarOrgano(
            new RegistrarOrganoComando(Guid.CreateVersion7(), "GOBIERNO", false, "REPRESENTANTES"),
            ct);
        Assert.True(organoNuevo.EsExito, organoNuevo.EsFallo ? organoNuevo.Error.Mensaje : string.Empty);

        var sesionPrimera = await servicioD43.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoNuevo.Valor.OrganoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(-2),
                AhoraBaseUtc.AddHours(-1),
                SociosHabilitados: 10,
                Presentes: 8,
                ConvocatoriaNumero: 1),
            ct);
        Assert.True(sesionPrimera.EsExito, sesionPrimera.EsFallo ? sesionPrimera.Error.Mensaje : string.Empty);

        var actaBytes = "ACTA_PRIMERA_ELECCION_D43"u8.ToArray();
        var resolucion = await servicioD43.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionPrimera.Valor.SesionId,
                "RES-GOB-001",
                "ELECCION",
                "Se elige primer representante de asamblea.",
                VotosFavor: 8,
                VotosContra: 0,
                Abstenciones: 0,
                VotoSecreto: true,
                new ActaResolucionEntrada(
                    "acta-primera-eleccion.pdf",
                    "INTERNA",
                    actaBytes,
                    IdPoliticaContableDigital,
                    Convert.ToHexStringLower(SHA256.HashData(actaBytes)),
                    actaBytes.LongLength)),
            ct);
        Assert.True(resolucion.EsExito, resolucion.EsFallo ? resolucion.Error.Mensaje : string.Empty);

        var posesion = await servicioD41.PosesionarParaServicio(
            new PosesionarDignatarioComando(
                Guid.CreateVersion7(),
                organoNuevo.Valor.OrganoId,
                escenario.SocioPrincipalId,
                "REPRESENTANTE_ASAMBLEA",
                "PRINCIPAL",
                FechaOperativaSemilla,
                ResolucionEleccionId: resolucion.Valor.ResolucionId),
            ct);

        Assert.True(posesion.Exito, posesion.Error?.Mensaje);
        Assert.Equal("REPRESENTANTE_ASAMBLEA", posesion.Datos!.Cargo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM gob_dignatario WHERE organo_id = @organoId;",
            new { organoId = organoNuevo.Valor.OrganoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-4")]
    public async Task Posesionar_FaltaUnRequisitoONoCumple_NoPosesionaListaPendientesYTermina()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        // Caso A: Sin verificaciones para cargo VOCAL en DIRECTIVO (G1 exige 5 requisitos).
        var cmdSinRequisitos = new PosesionarDignatarioComando(
            Guid.CreateVersion7(),
            escenario.OrganoDirectivoId,
            escenario.SocioPrincipalId,
            "PRESIDENTE",
            "PRINCIPAL",
            FechaOperativaSemilla);

        var respA = await servicio.PosesionarParaServicio(cmdSinRequisitos, ct);
        VerificarRechazo(respA, "E-GOB-REQUISITOS-PENDIENTES");
        Assert.Contains("ANTIGUEDAD_1_ANIO", respA.Error!.Mensaje, StringComparison.Ordinal);
        Assert.Contains("AL_DIA", respA.Error.Mensaje, StringComparison.Ordinal);
        VerificarSinDignatariosNiArchivos(almacenDir);

        // Caso B: Uno de los requisitos se marca Cumple = false con observación -> sigue pendiente y no posesiona.
        var parciales = ConstruirVerificacionesCompletas("G1", "VOCAL");
        parciales[0] = parciales[0] with { Cumple = false, Observacion = "Certificado en trámite" };

        var cmdNoCumple = new PosesionarDignatarioComando(
            Guid.CreateVersion7(),
            escenario.OrganoDirectivoId,
            escenario.SocioPrincipalId,
            "PRESIDENTE",
            "PRINCIPAL",
            FechaOperativaSemilla,
            Verificaciones: parciales);

        var respB = await servicio.PosesionarParaServicio(cmdNoCumple, ct);
        VerificarRechazo(respB, "E-GOB-REQUISITOS-PENDIENTES");
        VerificarSinDignatariosNiArchivos(almacenDir);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-5")]
    [Trait("Criterio", "SCRUM-106/CA-8")]
    public async Task Posesionar_OficialCumplimientoSocioYTercerizado_SeparaAnteriorCalculaVigenciaYRecibeAlertas()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, _) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        // 1. Primer oficial: socio interno (crea gob_dignatario + pla_oficial_cumplimiento).
        var primerOc = await servicio.PosesionarParaServicio(
            new PosesionarDignatarioComando(
                Guid.CreateVersion7(),
                escenario.OrganoCumplimientoId,
                escenario.SocioPrincipalId,
                "OFICIAL_CUMPLIMIENTO",
                "PRINCIPAL",
                FechaOperativaSemilla,
                OficialCumplimiento: new DesignacionOficialCumplimientoEntrada(
                    escenario.ResolucionEleccionId,
                    "INTERNO",
                    "TITULAR",
                    "SEPS-OC-2026-01",
                    FechaOperativaSemilla,
                    "UAFE-OC-01",
                    HorasCapacitacionPla: 0)),
            ct);
        Assert.True(primerOc.Exito, primerOc.Error?.Mensaje);
        Assert.NotNull(primerOc.Datos!.DignatarioId);
        Assert.NotNull(primerOc.Datos.OficialCumplimientoId);
        Assert.Equal(FechaOperativaSemilla.AddMonths(24), primerOc.Datos.VigenciaCalificacionHasta);
        Assert.Null(primerOc.Datos.OficialAnteriorSeparadoId);

        // 2. Segundo oficial: tercerizado externo no socio (opera directo sobre pla_contraparte sin gob_dignatario)
        // y separa automáticamente al oficial anterior.
        var segundoOc = await servicio.PosesionarParaServicio(
            new PosesionarDignatarioComando(
                Guid.CreateVersion7(),
                Guid.Empty,
                SocioId: null,
                "OFICIAL_CUMPLIMIENTO",
                "PRINCIPAL",
                FechaOperativaSemilla,
                OficialCumplimiento: new DesignacionOficialCumplimientoEntrada(
                    escenario.ResolucionEleccionId,
                    "TERCERIZADO",
                    "TITULAR",
                    "SEPS-OC-2026-02",
                    FechaOperativaSemilla,
                    "UAFE-OC-02",
                    PersonaId: escenario.PersonaExternaId,
                    HorasCapacitacionPla: 40)),
            ct);
        Assert.True(segundoOc.Exito, segundoOc.Error?.Mensaje);
        Assert.Null(segundoOc.Datos!.DignatarioId);
        Assert.NotNull(segundoOc.Datos.OficialCumplimientoId);
        Assert.Equal(primerOc.Datos.OficialCumplimientoId, segundoOc.Datos.OficialAnteriorSeparadoId);
        Assert.NotNull(segundoOc.Datos.FechaLimiteAvisoSalidaOc);
        Assert.Equal(FechaOperativaSemilla.AddMonths(24), segundoOc.Datos.VigenciaCalificacionHasta);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pla_oficial_cumplimiento WHERE fecha_separacion IS NULL;"));
        Assert.Equal(segundoOc.Datos.OficialCumplimientoId!.Value.ToString("D"), cn.ExecuteScalar<string>(
            "SELECT oficial_id FROM pla_oficial_cumplimiento WHERE fecha_separacion IS NULL;"));

        // El oficial designado vigente recibe alertas en pla_alerta_lavado; el separado es rechazado con E-PLA-001.
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var senalId = cn.QuerySingle<string>("SELECT senal_id FROM pla_senal_alerta LIMIT 1;");
        var alertaOk = cn.Execute(
            """
            INSERT INTO pla_alerta_lavado (alerta_lavado_id, contraparte_id, senal_id, fecha, monto, motivo, oficial_id)
            VALUES (@id, @contraparte, @senal, @fecha, 100000, 'Prueba receptor vigente', @oficial);
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                contraparte = segundoOc.Datos.ContraparteId!.Value.ToString("D"),
                senal = senalId,
                fecha = FechaOperativaSemilla.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                oficial = segundoOc.Datos.OficialCumplimientoId.Value.ToString("D"),
            });
        Assert.Equal(1, alertaOk);

        var exAlertaSeparado = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO pla_alerta_lavado (alerta_lavado_id, contraparte_id, senal_id, fecha, monto, motivo, oficial_id)
            VALUES (@id, @contraparte, @senal, @fecha, 100000, 'Prueba separado', @oficial);
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                contraparte = primerOc.Datos.ContraparteId!.Value.ToString("D"),
                senal = senalId,
                fecha = FechaOperativaSemilla.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                oficial = primerOc.Datos.OficialCumplimientoId!.Value.ToString("D"),
            }));
        Assert.Contains("E-PLA-001", exAlertaSeparado.Message, StringComparison.Ordinal);
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-6")]
    public async Task CandadoSql_DisparadoresDeUnidad_LleganComoErrorFuncionalSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, new FakeTimeProvider(AhoraBaseUtc));
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var organos = new OrganoRepositorio();
        var dignatarios = new DignatarioRepositorio();
        var oficiales = new OficialCumplimientoRepositorio();
        var verificaciones = new VerificacionRequisitoRepositorio();
        var archivos = new ArchivoDigitalRepositorio();
        var contrapartes = new ContraparteRepositorio();

        using var sesion = Establecer(escenario.Secretario);

        // 1. trg_gob_verificacion_requisito__cargo -> E-GOB-001
        var reqVocalG1 = ObtenerRequisitoId("G1", "VOCAL");
        var rechazoCargo = await ejecutor.EjecutarParaServicio<Guid>(
            Guid.CreateVersion7(),
            "Gobierno.CandadoCargoD41",
            "gob_verificacion_requisito",
            async (tx, token) =>
            {
                var organo = (await organos.ObtenerPorId(tx, escenario.OrganoGobiernoId, token))!;
                var dig = organo.Posesionar(Guid.CreateVersion7(), escenario.SocioPrincipalId, "REPRESENTANTE_ASAMBLEA", "PRINCIPAL", FechaOperativaSemilla).Valor;
                await dignatarios.Insertar(tx, dig, token);
                var arch = SICAFIN.Dominio.GestionDocumental.ArchivoDigital.Crear(
                    Guid.CreateVersion7(),
                    "evidencia.pdf",
                    SICAFIN.Dominio.GestionDocumental.TipoDocumental.Evidencia,
                    SICAFIN.Dominio.GestionDocumental.ClasificacionArchivo.Interna,
                    new string('a', 64),
                    10,
                    AhoraBaseUtc,
                    escenario.Secretario.Id,
                    IdPoliticaContableDigital).Valor;
                await archivos.Insertar(tx, arch, token);
                await verificaciones.Insertar(
                    tx,
                    Guid.CreateVersion7(),
                    new SICAFIN.Dominio.Gobierno.VerificacionRequisito(
                        dig.DignatarioId,
                        reqVocalG1,
                        FechaOperativaSemilla,
                        true,
                        arch.ArchivoId,
                        escenario.Secretario.Id,
                        null),
                    token);
                return new SalidaComando<Guid>(dig.DignatarioId.ToString("D"), dig.DignatarioId);
            },
            ct: ct);

        VerificarRechazo(rechazoCargo, "E-GOB-001");
        Assert.DoesNotContain("gob_verificacion_requisito", rechazoCargo.Error!.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TRIGGER", rechazoCargo.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 2. trg_pla_oficial_cumplimiento__uno_vigente -> E-PLA-002
        var contraparteId = Guid.CreateVersion7();
        var altaPrimerOc = await ejecutor.EjecutarParaServicio<Guid>(
            Guid.CreateVersion7(),
            "Gobierno.CandadoPrimerOc",
            "pla_oficial_cumplimiento",
            async (tx, token) =>
            {
                var cp = SICAFIN.Dominio.PrevencionLavado.Contraparte.Crear(
                    contraparteId,
                    escenario.PersonaExternaId,
                    "PROVEEDOR",
                    12,
                    12,
                    FechaOperativaSemilla).Valor;
                await contrapartes.InsertarContraparte(tx, cp, token);
                var oc1 = SICAFIN.Dominio.PrevencionLavado.OficialCumplimiento.Designar(
                    Guid.CreateVersion7(),
                    contraparteId,
                    "TERCERIZADO",
                    "TITULAR",
                    escenario.ResolucionEleccionId,
                    "SEPS-1",
                    FechaOperativaSemilla,
                    24,
                    "UAFE-1").Valor;
                await oficiales.Insertar(tx, oc1, token);
                return new SalidaComando<Guid>(oc1.OficialId.ToString("D"), oc1.OficialId);
            },
            ct: ct);
        Assert.True(altaPrimerOc.Exito, altaPrimerOc.Error?.Mensaje);

        var rechazoSegundoOcSinSeparar = await ejecutor.EjecutarParaServicio<Guid>(
            Guid.CreateVersion7(),
            "Gobierno.CandadoSegundoOc",
            "pla_oficial_cumplimiento",
            async (tx, token) =>
            {
                var oc2 = SICAFIN.Dominio.PrevencionLavado.OficialCumplimiento.Designar(
                    Guid.CreateVersion7(),
                    contraparteId,
                    "TERCERIZADO",
                    "TITULAR",
                    escenario.ResolucionEleccionId,
                    "SEPS-2",
                    FechaOperativaSemilla,
                    24,
                    "UAFE-2").Valor;
                await oficiales.Insertar(tx, oc2, token);
                return new SalidaComando<Guid>(oc2.OficialId.ToString("D"), oc2.OficialId);
            },
            ct: ct);

        VerificarRechazo(rechazoSegundoOcSinSeparar, "E-PLA-002");
        Assert.DoesNotContain("pla_oficial_cumplimiento", rechazoSegundoOcSinSeparar.Error!.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TRIGGER", rechazoSegundoOcSinSeparar.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-7")]
    public async Task PosesionarYCesar_IdempotenciaYConflicto_DevuelveOriginalYSinDuplicados()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, _) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var comandoPosesion = new PosesionarDignatarioComando(
            Guid.CreateVersion7(),
            escenario.OrganoGobiernoId,
            escenario.SocioPrincipalId,
            "REPRESENTANTE_ASAMBLEA",
            "PRINCIPAL",
            FechaOperativaSemilla);

        var primera = await servicio.PosesionarParaServicio(comandoPosesion, ct);
        var segunda = await servicio.PosesionarParaServicio(comandoPosesion, ct);

        Assert.True(primera.Exito, primera.Error?.Mensaje);
        Assert.True(segunda.Exito, segunda.Error?.Mensaje);
        Assert.Equal(primera.Datos!.DignatarioId, segunda.Datos!.DignatarioId);
        Assert.Equal(primera.Datos.FechaLimiteRegistroSeps, segunda.Datos.FechaLimiteRegistroSeps);

        VerificarRechazo(
            await servicio.PosesionarParaServicio(comandoPosesion with { Calidad = "SUPLENTE" }, ct),
            "E-COM-IDEMPOTENCIA-CONFLICTO");

        var comandoCese = new CesarDignatarioComando(
            Guid.CreateVersion7(),
            escenario.OrganoGobiernoId,
            primera.Datos.DignatarioId!.Value,
            FechaOperativaSemilla,
            "RENUNCIA");

        var cese1 = await servicio.CesarParaServicio(comandoCese, ct);
        var cese2 = await servicio.CesarParaServicio(comandoCese, ct);
        Assert.True(cese1.Exito, cese1.Error?.Mensaje);
        Assert.True(cese2.Exito, cese2.Error?.Mensaje);
        Assert.Equal(cese1.Datos!.DignatarioId, cese2.Datos!.DignatarioId);

        VerificarRechazo(
            await servicio.CesarParaServicio(comandoCese with { MotivoCese = "REMOCION" }, ct),
            "E-COM-IDEMPOTENCIA-CONFLICTO");

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM gob_dignatario;"));
    }

    [Theory]
    [InlineData("SIN_SESION", "E-SEG-SESION")]
    [InlineData("CAJERO", "E-SEG-PERMISO-DENEGADO")]
    [InlineData("AUDITOR", "E-SEG-AUDITOR-SOLO-LECTURA")]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    public async Task Posesionar_AutorizacionInvalida_RechazaSinPersistir(string modo, string codigoEsperado)
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, almacenDir) = CrearServicio();
        var comando = new PosesionarDignatarioComando(
            Guid.CreateVersion7(),
            escenario.OrganoGobiernoId,
            escenario.SocioPrincipalId,
            "REPRESENTANTE_ASAMBLEA",
            "PRINCIPAL",
            FechaOperativaSemilla);

        using var sesion = modo switch
        {
            "CAJERO" => Establecer(escenario.Cajero),
            "AUDITOR" => Establecer(escenario.Auditor),
            _ => null,
        };

        VerificarRechazo(await servicio.PosesionarParaServicio(comando, ct), codigoEsperado);
        VerificarSinDignatariosNiArchivos(almacenDir);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    [Trait("Criterio", "SCRUM-106/CA-2")]
    [Trait("Criterio", "SCRUM-106/CA-8")]
    public async Task AdaptadorGrpcYModuloGobierno_PosesionaYCesaEndToEnd()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var almacenDir = Path.Combine(CarpetaTemporal, "almacen_grpc_d41");

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = CarpetaTemporal,
            EnvironmentName = "Development",
        });
        builder.Configuration["AlmacenArchivos:Directorio"] = almacenDir;
        builder.Services.AddGrpc();
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        builder.Services.AddSingleton(CrearFabrica());
        await using var aplicacion = builder.Build();
        RegistroServicios.Mapear(aplicacion, modulos);

        var rutas = ((IEndpointRouteBuilder)aplicacion).DataSources.SelectMany(f => f.Endpoints).OfType<RouteEndpoint>().ToArray();
        Assert.Single(rutas, r => r.RoutePattern.RawText == "/sicafin.gobierno.v1.ServicioGobierno/PosesionarDignatario");
        Assert.Single(rutas, r => r.RoutePattern.RawText == "/sicafin.gobierno.v1.ServicioGobierno/CesarDignatario");

        await using var ambito = aplicacion.Services.CreateAsyncScope();
        var grpc = ActivatorUtilities.CreateInstance<GobiernoGrpc>(ambito.ServiceProvider);
        var contexto = new ContextoGrpc(ct);
        using var sesion = Establecer(escenario.Secretario);

        var solPosesion = CrearContrato(
            "Gobierno.PosesionarDignatarioSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("organo_id", escenario.OrganoGobiernoId.ToString("D")),
            ("socio_id", escenario.SocioPrincipalId.ToString("D")),
            ("fecha_posesion", FechaOperativaSemilla.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        EstablecerEnum(solPosesion, "cargo", 5);   // REPRESENTANTE_ASAMBLEA
        EstablecerEnum(solPosesion, "calidad", 1); // PRINCIPAL

        var respPosesion = await InvocarGrpcAsync(grpc, nameof(GobiernoGrpc.PosesionarDignatario), solPosesion, contexto);
        Assert.True(LeerCampo<bool>(respPosesion, "exito"));
        var dignatarioMsg = LeerCampo<IMessage>(respPosesion, "dignatario");
        var dignatarioId = LeerCampo<string>(dignatarioMsg, "dignatario_id");
        Assert.False(string.IsNullOrWhiteSpace(dignatarioId));

        var solCese = CrearContrato(
            "Gobierno.CesarDignatarioSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("organo_id", escenario.OrganoGobiernoId.ToString("D")),
            ("dignatario_id", dignatarioId),
            ("fecha_cese", FechaOperativaSemilla.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        EstablecerEnum(solCese, "motivo_cese", 2); // RENUNCIA

        var respCese = await InvocarGrpcAsync(grpc, nameof(GobiernoGrpc.CesarDignatario), solCese, contexto);
        Assert.True(LeerCampo<bool>(respCese, "exito"));

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private (ServicioPosesionarDignatario Servicio, string AlmacenDir) CrearServicio()
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultas = new ConsultaSql(fabrica);
        var almacenDir = Path.Combine(CarpetaTemporal, "almacen_archivos_d41");

        var servicio = new ServicioPosesionarDignatario(
            ejecutor,
            new OrganoRepositorio(),
            new DignatarioRepositorio(),
            new OficialCumplimientoRepositorio(),
            new ContraparteRepositorio(),
            new GrupoCajaRepositorio(consultas),
            new VerificacionRequisitoRepositorio(),
            new ArchivoDigitalRepositorio(),
            new AlmacenArchivoDigitalLocal(almacenDir),
            new ParametrosVigentes(consultas),
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            reloj);

        return (servicio, almacenDir);
    }

    private ServicioRegistrarSesionYResoluciones CrearServicioD43()
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var almacenDir = Path.Combine(CarpetaTemporal, "almacen_d43_d41");

        return new ServicioRegistrarSesionYResoluciones(
            uow,
            new SesionActual(),
            new OrganoRepositorio(),
            new SesionRepositorio(),
            new ConceptoCargoRepositorio(),
            new CargoSocioRepositorio(),
            new ArchivoDigitalRepositorio(),
            new AlmacenArchivoDigitalLocal(almacenDir),
            traductor,
            reloj);
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private List<VerificacionRequisitoPosesionEntrada> ConstruirVerificacionesCompletas(string codigoGrupo, string cargoNormativo)
    {
        using var cn = AbrirConexion();
        var reqIds = cn.Query<string>(
            """
            SELECT r.requisito_id
            FROM reg_requisito_cargo r
            JOIN reg_grupo_caja g ON g.grupo_id = r.grupo_id
            WHERE g.codigo = @codigoGrupo AND r.cargo = @cargoNormativo
            ORDER BY r.requisito ASC;
            """,
            new { codigoGrupo, cargoNormativo }).ToArray();

        return reqIds.Select((id, idx) =>
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes($"RESPALDO_{codigoGrupo}_{cargoNormativo}_{idx}");
            var huella = Convert.ToHexStringLower(SHA256.HashData(bytes));
            return new VerificacionRequisitoPosesionEntrada(
                Guid.ParseExact(id, "D"),
                Cumple: true,
                Observacion: "Verificado en posesión",
                new RespaldoRequisitoEntrada(
                    $"respaldo-{idx}.pdf",
                    "INTERNA",
                    bytes,
                    IdPoliticaContableDigital,
                    huella,
                    bytes.LongLength));
        }).ToList();
    }

    private Guid ObtenerRequisitoId(string codigoGrupo, string cargoNormativo)
    {
        using var cn = AbrirConexion();
        var texto = cn.QuerySingle<string>(
            """
            SELECT r.requisito_id
            FROM reg_requisito_cargo r
            JOIN reg_grupo_caja g ON g.grupo_id = r.grupo_id
            WHERE g.codigo = @codigoGrupo AND r.cargo = @cargoNormativo
            ORDER BY r.requisito ASC
            LIMIT 1;
            """,
            new { codigoGrupo, cargoNormativo });
        return Guid.ParseExact(texto, "D");
    }

    private void SembrarFeriado(DateOnly fecha, string nombre)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde)
            VALUES (@id, @fecha, @nombre, 'LOCAL', @fecha);
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                nombre,
            });
    }

    private void ReclasificarCajaAGrupo(string codigoGrupo, long activos)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
            ) VALUES (
                @institucionId, '1790000000106', 'Caja Comunal D4.1', 'COMUNAL', 'SEPS-D41-001', '2025-01-01',
                'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000106', 'd41@ejemplo.ec'
            );
            INSERT INTO reg_historial_grupo (institucion_id, fecha_corte, grupo_id, activos_totales, segmento_sfps)
            VALUES (
                @institucionId,
                @fecha,
                (SELECT grupo_id FROM reg_grupo_caja WHERE codigo = @codigoGrupo LIMIT 1),
                @activos,
                @segmento
            );
            """,
            new
            {
                institucionId = Guid.CreateVersion7().ToString("D"),
                fecha = FechaOperativaSemilla.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                codigoGrupo,
                activos,
                segmento = codigoGrupo == "G3" ? "5" : null,
            },
            tx);
        tx.Commit();
    }

    private EscenarioD41 PrepararEscenario()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var secretario = SembrarUsuario(cn, tx, "secretario.d41", "1740000001", IdRolSecretario, "SECRETARIO");
        var auditor = SembrarUsuario(cn, tx, "auditor.d41", "1740000002", IdRolAuditor, "AUDITOR");
        var cajero = SembrarUsuario(cn, tx, "cajero.d41", "1740000003", IdRolCajero, "CAJERO");

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rol, @permisoPosesionar, 0),
                   (@rol, @permisoSesiones, 0);
            """,
            new
            {
                rol = IdRolSecretario.ToString("D"),
                permisoPosesionar = ServicioPosesionarDignatario.PermisoPosesionarDignatario,
                permisoSesiones = ServicioRegistrarSesionYResoluciones.PermisoRegistrarSesionYResoluciones,
            },
            tx);

        var organoDirectivoId = Guid.CreateVersion7();
        var organoGobiernoId = Guid.CreateVersion7();
        var organoCumplimientoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@dir, 'DIRECTIVO', 0, 'SOCIOS'),
                   (@gob, 'GOBIERNO', 0, 'REPRESENTANTES'),
                   (@pla, 'CUMPLIMIENTO', 0, 'SOCIOS');
            """,
            new
            {
                dir = organoDirectivoId.ToString("D"),
                gob = organoGobiernoId.ToString("D"),
                pla = organoCumplimientoId.ToString("D"),
            },
            tx);

        var sesionId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-11-26T14:00:00.000Z', 5, 4, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionId, 'RES-D41-001', 'ELECCION', 'Resolución de elección y designación.', 4, 0, 0, 0);
            """,
            new
            {
                sesionId = sesionId.ToString("D"),
                organoId = organoDirectivoId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
            },
            tx);

        var socioPrincipalId = InsertarPersonaYSocio(cn, tx, "SOC-D41-001", "1741000001", "María", "Quishpe");
        var socioSecundarioId = InsertarPersonaYSocio(cn, tx, "SOC-D41-002", "1741000002", "Carlos", "Mendoza");
        var personaExternaId = InsertarPersona(cn, tx, "1741000003", "Lucía", "Andrade");

        tx.Commit();
        return new EscenarioD41(
            secretario,
            auditor,
            cajero,
            organoDirectivoId,
            organoGobiernoId,
            organoCumplimientoId,
            resolucionId,
            socioPrincipalId,
            socioSecundarioId,
            personaExternaId);
    }

    private static Guid InsertarPersona(
        SqliteConnection cn,
        SqliteTransaction tx,
        string identificacion,
        string nombres,
        string apellidos)
    {
        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombres, @apellidos,
                '1988-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T00:00:00.000Z'
            );
            """,
            new { personaId = personaId.ToString("D"), identificacion, nombres, apellidos },
            tx);
        return personaId;
    }

    private static Guid InsertarPersonaYSocio(
        SqliteConnection cn,
        SqliteTransaction tx,
        string numeroSocio,
        string identificacion,
        string nombres,
        string apellidos)
    {
        var personaId = InsertarPersona(cn, tx, identificacion, nombres, apellidos);
        var socioId = Guid.CreateVersion7();
        cn.Execute(
            "INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador) VALUES (@socioId, @personaId, @numeroSocio, '2024-01-01', 'ACTIVO', 1);",
            new { socioId = socioId.ToString("D"), personaId = personaId.ToString("D"), numeroSocio },
            tx);
        return socioId;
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
        var personaId = InsertarPersona(cn, tx, identificacion, nombre, "Usuario");
        cn.Execute(
            """
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @ahora, '127.0.0.1', 'Prueba D4.1', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuario.Id.ToString("D"),
                nombre,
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

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigoEsperado)
    {
        Assert.True(respuesta.EsFallo);
        Assert.Equal(default, respuesta.Datos);
        Assert.False(respuesta.Error!.EsTecnico);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

    private void VerificarSinDignatariosNiArchivos(string almacenDir)
    {
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM gob_dignatario;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM gob_verificacion_requisito;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cmp_archivo_digital;"));
        if (Directory.Exists(almacenDir))
        {
            Assert.Empty(Directory.GetFiles(almacenDir));
        }
    }

    private static void EstablecerEnum(IMessage mensaje, string campo, int valor)
    {
        var descriptor = mensaje.Descriptor.FindFieldByName(campo);
        descriptor.Accessor.SetValue(mensaje, Enum.ToObject(descriptor.EnumType.ClrType, valor));
    }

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
        protected override string MethodCore => "/sicafin.gobierno.v1.ServicioGobierno/PosesionarDignatario";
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

    private sealed record EscenarioD41(
        UsuarioPrueba Secretario,
        UsuarioPrueba Auditor,
        UsuarioPrueba Cajero,
        Guid OrganoDirectivoId,
        Guid OrganoGobiernoId,
        Guid OrganoCumplimientoId,
        Guid ResolucionEleccionId,
        Guid SocioPrincipalId,
        Guid SocioSecundarioId,
        Guid PersonaExternaId);
}
