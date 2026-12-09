using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D11;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavadoDeActivos;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.D12;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.D11;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D11;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-91")]
public sealed class ServicioGenerarROSYRegistrarSuEnvioManualPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    private static readonly Guid IdRolOficial = Guid.Parse("3907235b-8e5f-5c1a-9303-cf24aa7c4dbd");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid SenalRechazoEfectivoMaximoId = Guid.Parse("f973cade-c36e-505c-9849-6ae29eedfc74");
    private static readonly Guid ArticuloPlazoRosId = Guid.Parse("b55f4511-bedf-52fe-86fd-3106e7413077");

    public ServicioGenerarROSYRegistrarSuEnvioManualPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-1")]
    [Trait("Criterio", "SCRUM-91/CA-2")]
    [Trait("Criterio", "SCRUM-91/CA-3")]
    [Trait("Criterio", "SCRUM-91/CA-8")]
    public async Task ReportarYRegistrarEnvioManual_FlujoPrincipal_GeneraExpedienteSinUafeYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaReportar = SembrarAlerta(esc, "CERRADA", "REPORTAR", "Operación inusual confirmada.");
        var alertaDescartar = SembrarAlerta(esc, "CERRADA", "DESCARTAR", "Operación justificada.");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarROSYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        // Precondición CA-1: rechaza alerta cerrada con DESCARTAR.
        var rechazo = await servicio.ReportarRos(
            new ReportarRosComando(Guid.CreateVersion7(), alertaDescartar),
            ct);
        Assert.True(rechazo.EsFallo);
        Assert.Equal(ReporteRos.CodigoErrorPrecondicion, rechazo.Error.Codigo);

        // Genera ROS desde alerta cerrada con REPORTAR (CA-1, CA-2, CA-3).
        var generado = await servicio.ReportarRos(
            new ReportarRosComando(Guid.CreateVersion7(), alertaReportar, FechaOperativaSemilla),
            ct);
        Assert.True(generado.EsExito, generado.EsFallo ? generado.Error.Mensaje : string.Empty);
        Assert.Equal(alertaReportar, generado.Valor.AlertaLavadoId);
        Assert.Equal(5, generado.Valor.PlazoRosDiasTermino);
        Assert.Equal(new DateOnly(2026, 12, 3), generado.Valor.FechaLimiteEnvio);
        Assert.False(generado.Valor.Enviado);
        Assert.Equal(ReporteRos.ModoEnvioManual, generado.Valor.ModoEnvio);
        Assert.Contains("\"conexion_uafe\":false", generado.Valor.ContenidoExpediente, StringComparison.Ordinal);
        Assert.Equal(64, generado.Valor.Sha256Archivo.Length);

        // No duplica ROS para la misma alerta.
        var duplicado = await servicio.ReportarRos(
            new ReportarRosComando(Guid.CreateVersion7(), alertaReportar, FechaOperativaSemilla),
            ct);
        Assert.True(duplicado.EsFallo);
        Assert.Equal(ServicioGenerarROSYRegistrarSuEnvioManual.CodigoErrorRosDuplicado, duplicado.Error.Codigo);

        // Registra constancia de envío manual al portal UAFE (CA-1, CA-3).
        var enviado = await servicio.RegistrarEnvioRos(
            new RegistrarEnvioRosComando(
                Guid.CreateVersion7(),
                generado.Valor.RosId,
                new DateOnly(2026, 12, 1),
                "UAFE-2026-ROS-9012"),
            ct);
        Assert.True(enviado.EsExito, enviado.EsFallo ? enviado.Error.Mensaje : string.Empty);
        Assert.True(enviado.Valor.Enviado);
        Assert.True(enviado.Valor.DentroDePlazo);
        Assert.Equal("UAFE-2026-ROS-9012", enviado.Valor.NumeroUafe);
        Assert.Equal(ReporteRos.ModoEnvioManual, enviado.Valor.ModoEnvio);

        // CA-3: el servicio no depende de HttpClient ni realiza envíos automáticos a UAFE.
        Assert.DoesNotContain(
            typeof(ServicioGenerarROSYRegistrarSuEnvioManual).GetConstructors().SelectMany(static c => c.GetParameters()),
            static p => p.ParameterType == typeof(HttpClient));

        using var cn = AbrirConexion();
        var fila = cn.QuerySingle<(string FechaConocimiento, string FechaEnvio, string NumeroUafe)>(
            "SELECT fecha_conocimiento, fecha_envio, numero_uafe FROM pla_reporte_ros WHERE ros_id = @id;",
            new { id = generado.Valor.RosId.ToString("D") });
        Assert.Equal("2026-11-26", fila.FechaConocimiento);
        Assert.Equal("2026-12-01", fila.FechaEnvio);
        Assert.Equal("UAFE-2026-ROS-9012", fila.NumeroUafe);

        // N-09: cero retenciones o bloqueos automáticos de fondos.
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_bloqueo_ahorro;"));

        // CA-8: bitácora encadenada (INSERT y UPDATE en pla_reporte_ros con la sesión del oficial).
        var eventos = cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM aud_bitacora_auditoria
            WHERE tabla = 'pla_reporte_ros'
              AND registro_id = @id
              AND accion IN ('INSERT', 'UPDATE')
              AND sesion_usuario_id = @sesionId;
            """,
            new { id = generado.Valor.RosId.ToString("D"), sesionId = esc.OficialUsuario.SesionId.ToString("D") });
        Assert.Equal(2L, eventos);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-2")]
    public async Task ReportarRos_LeePlazoRosParametrizadoEnBaseDeDatos()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, "CERRADA", "REPORTAR", "Prueba de plazo parametrizado.");

        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                UPDATE reg_parametro_normativo
                SET vigente_hasta = '2026-11-25'
                WHERE codigo = 'PLAZO_ROS' AND vigente_hasta IS NULL;

                INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
                VALUES (@id, @articuloId, 'PLAZO_ROS', 3, 'DIAS_TERMINO', '2026-11-26', '2026-11-26T00:00:00.000Z');
                """,
                new { id = Guid.CreateVersion7().ToString("D"), articuloId = ArticuloPlazoRosId.ToString("D") });
        }

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarROSYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        var res = await servicio.ReportarRos(
            new ReportarRosComando(Guid.CreateVersion7(), alertaId, FechaOperativaSemilla),
            ct);

        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);
        Assert.Equal(3, res.Valor.PlazoRosDiasTermino);
        // Jueves 2026-11-26 + 3 días término (V 27, L 30, M 1) = 2026-12-01.
        Assert.Equal(new DateOnly(2026, 12, 1), res.Valor.FechaLimiteEnvio);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-4")]
    public async Task ReportarRosManual_SinAlertaAutomaticaPrevia_CreaAlertaManualYRos()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarROSYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        var res = await servicio.ReportarRos(
            new ReportarRosComando(
                Guid.CreateVersion7(),
                AlertaLavadoId: null,
                FechaConocimiento: FechaOperativaSemilla,
                ContraparteId: esc.ContraparteSocioId,
                SenalId: SenalRechazoEfectivoMaximoId,
                MontoCentavos: Dinero.DeDolares(9_200m).Centavos,
                MotivoManual: "Patrón manual HU022 detectado por el oficial.",
                AnalisisManual: "Operaciones inusuales concatenadas fuera de regla automática."),
            ct);

        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);
        Assert.NotEqual(Guid.Empty, res.Valor.AlertaLavadoId);
        Assert.Equal(esc.OficialVigenteId, res.Valor.OficialId);

        using var cn = AbrirConexion();
        var alerta = cn.QuerySingle<(string Estado, string Decision)>(
            "SELECT estado, decision FROM pla_alerta_lavado WHERE alerta_lavado_id = @id;",
            new { id = res.Valor.AlertaLavadoId.ToString("D") });
        Assert.Equal(AlertaLavado.EstadoCerrada, alerta.Estado);
        Assert.Equal(AlertaLavado.DecisionReportar, alerta.Decision);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-5")]
    public async Task AprobacionComiteCumplimiento_Parametrizable_ExigeSesionValidaCuandoEstaActiva()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, "CERRADA", "REPORTAR", "Requiere comité por grupo normativo.");

        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
                VALUES (@id, @articuloId, 'ROS_REQUIERE_APROBACION_COMITE', 1, 'LOGICO', '2026-11-26', '2026-11-26T00:00:00.000Z');
                """,
                new { id = Guid.CreateVersion7().ToString("D"), articuloId = ArticuloPlazoRosId.ToString("D") });
        }

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarROSYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        // Sin sesión de comité -> rechazo funcional.
        var sinComite = await servicio.ReportarRos(
            new ReportarRosComando(Guid.CreateVersion7(), alertaId, FechaOperativaSemilla),
            ct);
        Assert.True(sinComite.EsFallo);
        Assert.Equal(ReporteRos.CodigoErrorComite, sinComite.Error.Codigo);

        // Con sesión de órgano GOBIERNO (no CUMPLIMIENTO) -> rechazo funcional.
        var organoIncorrecto = await servicio.ReportarRos(
            new ReportarRosComando(Guid.CreateVersion7(), alertaId, FechaOperativaSemilla, SesionComiteId: esc.SesionGobiernoId),
            ct);
        Assert.True(organoIncorrecto.EsFallo);
        Assert.Equal(ReporteRos.CodigoErrorComite, organoIncorrecto.Error.Codigo);

        // Con sesión válida del Comité de Cumplimiento -> éxito.
        var conComite = await servicio.ReportarRos(
            new ReportarRosComando(Guid.CreateVersion7(), alertaId, FechaOperativaSemilla, SesionComiteId: esc.SesionComiteCumplimientoId),
            ct);
        Assert.True(conComite.EsExito, conComite.EsFallo ? conComite.Error.Mensaje : string.Empty);
        Assert.Equal(esc.SesionComiteCumplimientoId, conComite.Valor.SesionComiteId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-6")]
    public void DisparadoresSql_SeTraducenACodigoFuncionalSinTextoSql()
    {
        var esc = SembrarEscenario(incluirOficialSeparado: true);
        var alertaId = SembrarAlerta(esc, "CERRADA", "REPORTAR", "Alerta para disparadores.");
        var traductor = new TraductorErrores();

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        // 1. trg_pla_alerta_lavado__oficial_vigente -> E-PLA-001.
        var exOficial = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO pla_alerta_lavado (
                alerta_lavado_id, contraparte_id, senal_id, transaccion_id, fecha, monto, motivo, estado, oficial_id
            ) VALUES (
                @id, @cId, @sId, NULL, '2026-11-26', 100000, 'Oficial separado', 'PENDIENTE', @oficialSep
            );
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                cId = esc.ContraparteSocioId.ToString("D"),
                sId = SenalRechazoEfectivoMaximoId.ToString("D"),
                oficialSep = esc.OficialSeparadoId!.Value.ToString("D"),
            },
            tx));
        var errOficial = traductor.Traducir(exOficial);
        Assert.Equal("E-PLA-001", errOficial.Codigo);
        Assert.DoesNotContain("SQLite Error", errOficial.Mensaje, StringComparison.OrdinalIgnoreCase);

        // Insertar un ROS para probar inmutabilidad y no borrado.
        var rosId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO pla_reporte_ros (ros_id, alerta_lavado_id, fecha_conocimiento, oficial_id)
            VALUES (@rosId, @alertaId, '2026-11-26', @oficialId);
            """,
            new
            {
                rosId = rosId.ToString("D"),
                alertaId = alertaId.ToString("D"),
                oficialId = esc.OficialVigenteId.ToString("D"),
            },
            tx);

        // 2. trg_pla_reporte_ros__solo_insercion -> E-DAT-002.
        var exInmutable = Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE pla_reporte_ros SET fecha_conocimiento = '2026-11-25' WHERE ros_id = @rosId;",
            new { rosId = rosId.ToString("D") },
            tx));
        var errInmutable = traductor.Traducir(exInmutable);
        Assert.Equal("E-DAT-002", errInmutable.Codigo);
        Assert.DoesNotContain("SQLite Error", errInmutable.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 3. trg_pla_reporte_ros__no_delete -> E-DAT-001.
        var exDelete = Assert.Throws<SqliteException>(() => cn.Execute(
            "DELETE FROM pla_reporte_ros WHERE ros_id = @rosId;",
            new { rosId = rosId.ToString("D") },
            tx));
        var errDelete = traductor.Traducir(exDelete);
        Assert.Equal("E-DAT-001", errDelete.Codigo);
        Assert.DoesNotContain("SQLite Error", errDelete.Mensaje, StringComparison.OrdinalIgnoreCase);

        tx.Rollback();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-7")]
    public async Task ComandoRepetido_ConMismoId_DevuelveOriginalSinDuplicarYRechazaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, "CERRADA", "REPORTAR", "Idempotencia ROS.");
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarROSYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        var cmdReportar = Guid.CreateVersion7();
        var r1 = await servicio.ReportarRos(new ReportarRosComando(cmdReportar, alertaId, FechaOperativaSemilla), ct);
        var r2 = await servicio.ReportarRos(new ReportarRosComando(cmdReportar, alertaId, FechaOperativaSemilla), ct);
        Assert.True(r1.EsExito);
        Assert.True(r2.EsExito);
        Assert.Equal(r1.Valor.RosId, r2.Valor.RosId);

        var conflictoReportar = await servicio.ReportarRos(
            new ReportarRosComando(cmdReportar, alertaId, FechaOperativaSemilla.AddDays(1)),
            ct);
        Assert.True(conflictoReportar.EsFallo);
        Assert.Equal(ServicioGenerarROSYRegistrarSuEnvioManual.CodigoErrorIdempotenciaConflicto, conflictoReportar.Error.Codigo);

        var cmdEnvio = Guid.CreateVersion7();
        var e1 = await servicio.RegistrarEnvioRos(
            new RegistrarEnvioRosComando(cmdEnvio, r1.Valor.RosId, new DateOnly(2026, 12, 1), "UAFE-IDEMP-01"),
            ct);
        var e2 = await servicio.RegistrarEnvioRos(
            new RegistrarEnvioRosComando(cmdEnvio, r1.Valor.RosId, new DateOnly(2026, 12, 1), "UAFE-IDEMP-01"),
            ct);
        Assert.True(e1.EsExito);
        Assert.True(e2.EsExito);
        Assert.Equal("UAFE-IDEMP-01", e2.Valor.NumeroUafe);

        var conflictoEnvio = await servicio.RegistrarEnvioRos(
            new RegistrarEnvioRosComando(cmdEnvio, r1.Valor.RosId, new DateOnly(2026, 12, 1), "UAFE-OTRO-02"),
            ct);
        Assert.True(conflictoEnvio.EsFallo);
        Assert.Equal(ServicioGenerarROSYRegistrarSuEnvioManual.CodigoErrorIdempotenciaConflicto, conflictoEnvio.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_reporte_ros WHERE alerta_lavado_id = @id;", new { id = alertaId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-9")]
    public async Task Auditor_SoloLecturaEvaluadora_ConsultaRosPeroNoPuedeGenerarNiRegistrarEnvio()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, "CERRADA", "REPORTAR", "Reserva legal ROS.");
        var servicio = CrearServicio();

        Guid rosId;
        using (EstablecerSesion(esc.OficialUsuario, [ServicioGenerarROSYRegistrarSuEnvioManual.RolOficialCumplimiento]))
        {
            var gen = await servicio.ReportarRos(new ReportarRosComando(Guid.CreateVersion7(), alertaId, FechaOperativaSemilla), ct);
            Assert.True(gen.EsExito);
            rosId = gen.Valor.RosId;
        }

        using (EstablecerSesion(esc.AuditorUsuario, [ServicioGenerarROSYRegistrarSuEnvioManual.RolAuditor]))
        {
            var consulta = await servicio.ConsultarReportesRos(new ConsultarReportesRosConsulta(), ct);
            Assert.True(consulta.EsExito, consulta.EsFallo ? consulta.Error.Mensaje : string.Empty);
            Assert.Contains(consulta.Valor, r => r.RosId == rosId);

            var intentoReportar = await servicio.ReportarRos(
                new ReportarRosComando(Guid.CreateVersion7(), alertaId, FechaOperativaSemilla),
                ct);
            Assert.True(intentoReportar.EsFallo);
            Assert.Equal(ServicioGenerarROSYRegistrarSuEnvioManual.CodigoErrorAuditorSoloLectura, intentoReportar.Error.Codigo);

            var intentoEnvio = await servicio.RegistrarEnvioRos(
                new RegistrarEnvioRosComando(Guid.CreateVersion7(), rosId, new DateOnly(2026, 12, 1), "UAFE-AUD-01"),
                ct);
            Assert.True(intentoEnvio.EsFallo);
            Assert.Equal(ServicioGenerarROSYRegistrarSuEnvioManual.CodigoErrorAuditorSoloLectura, intentoEnvio.Error.Codigo);
        }

        using var cn = AbrirConexion();
        var fechaEnvio = cn.ExecuteScalar<string?>(
            "SELECT fecha_envio FROM pla_reporte_ros WHERE ros_id = @id;",
            new { id = rosId.ToString("D") });
        Assert.Null(fechaEnvio);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-1")]
    [Trait("Criterio", "SCRUM-91/CA-9")]
    public async Task AdaptadorGrpcYModuloD11_ReportanRegistranEnvioYConsultanRos()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, "CERRADA", "REPORTAR", "Flujo gRPC ROS.");

        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["BaseDeDatos:Ruta"] = RutaBase })
            .Build();
        servicios.AddSingleton<IConfiguration>(config);
        servicios.AddSingleton<IHostEnvironment>(new EntornoPrueba());
        servicios.AddSingleton<ISesion, SesionActual>();
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddSingleton(_ => CrearFabrica());
        servicios.AddSingleton<ITraductorErrores, TraductorErrores>();
        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        servicios.AddScoped<IParametrosVigentes, ParametrosVigentes>();
        servicios.AddScoped<ConsultaSql>();
        new ModuloPrevencionDeLavado().RegistrarServicios(servicios, config);

        await using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();
        var generarRos = alcance.ServiceProvider.GetRequiredService<ServicioGenerarROSYRegistrarSuEnvioManual>();
        var mantenimiento = alcance.ServiceProvider.GetRequiredService<ServicioMantenerListasFactoresYSenalesDeAlerta>();
        var grpc = new PrevencionDeLavadoGrpc(mantenimiento, generarRos: generarRos);
        var llamada = new ContextoGrpcPrueba(ct);

        string rosIdTexto;
        using (EstablecerSesion(esc.OficialUsuario, [ServicioGenerarROSYRegistrarSuEnvioManual.RolOficialCumplimiento]))
        {
            var solReportar = CrearContratoD11(
                "ReportarRosSolicitud",
                ("comando_id", CrearContratoComun("ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("alerta_lavado_id", alertaId.ToString("D")),
                ("fecha_conocimiento", "2026-11-26"));
            var respReportar = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.ReportarRos), solReportar, llamada);
            Assert.True(LeerCampo<bool>(respReportar, "exito"));
            rosIdTexto = LeerCampo<string>(respReportar, "ros_id");
            Assert.Equal(ReporteRos.ModoEnvioManual, LeerCampo<string>(respReportar, "modo_envio"));

            var solEnvio = CrearContratoD11(
                "RegistrarEnvioRosSolicitud",
                ("comando_id", CrearContratoComun("ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("ros_id", rosIdTexto),
                ("fecha_envio", "2026-12-01"),
                ("numero_uafe", "UAFE-GRPC-2026-01"));
            var respEnvio = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.RegistrarEnvioRos), solEnvio, llamada);
            Assert.True(LeerCampo<bool>(respEnvio, "exito"));
            Assert.True(LeerCampo<bool>(respEnvio, "enviado"));
        }

        using (EstablecerSesion(esc.AuditorUsuario, [ServicioGenerarROSYRegistrarSuEnvioManual.RolAuditor]))
        {
            var solConsultar = CrearContratoD11("ConsultarReportesRosSolicitud", ("filtro_envio", "ENVIADO"));
            var respConsultar = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.ConsultarReportesRos), solConsultar, llamada);
            Assert.True(LeerCampo<bool>(respConsultar, "exito"));
            var lista = LeerCampo<System.Collections.IList>(respConsultar, "reportes");
            Assert.Single(lista);
        }
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioGenerarROSYRegistrarSuEnvioManual CrearServicio()
    {
        var fabrica = CrearFabrica();
        var sesion = new SesionActual();
        var traductor = new TraductorErrores();
        var unidad = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(unidad, traductor);
        var parametros = new ParametrosVigentes(new ConsultaSql(fabrica));

        return new ServicioGenerarROSYRegistrarSuEnvioManual(
            ejecutor,
            unidad,
            new AlertaLavadoRepositorio(),
            new ReporteRosRepositorio(),
            parametros,
            new SesionUsuarioRepositorio(),
            sesion,
            traductor);
    }

    private EscenarioSembrado SembrarEscenario(bool incluirOficialSeparado = false)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var oficialUsuario = CrearUsuarioConRol(
            cn,
            tx,
            "oficial.d113",
            "1710000111",
            IdRolOficial,
            ServicioGenerarROSYRegistrarSuEnvioManual.PermisoGenerarRos);
        var auditorUsuario = CrearUsuarioConRol(
            cn,
            tx,
            "auditor.d113",
            "1710000133",
            IdRolAuditor,
            ServicioGenerarROSYRegistrarSuEnvioManual.PermisoGenerarRos);

        var personaSocioId = Guid.CreateVersion7();
        var contraparteSocioId = Guid.CreateVersion7();
        var personaOficialId = Guid.CreateVersion7();
        var contraparteOficialId = Guid.CreateVersion7();
        var organoGobiernoId = Guid.CreateVersion7();
        var sesionGobiernoId = Guid.CreateVersion7();
        var organoCumplimientoId = Guid.CreateVersion7();
        var sesionComiteCumplimientoId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var oficialVigenteId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pSocio, 'N', 'C', '0912345611', 'María', 'Quispe',
                '1988-07-15', 'F', 'CASADO', 'ECU', 'ECU', 'SECUNDARIA',
                'AGRICULTOR', 'AGRICULTURA', 60000, 0, '2026-11-26T08:00:00.000Z'
            ), (
                @pOficial, 'N', 'C', '0923456711', 'Carlos', 'Paredes',
                '1985-05-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'FINANZAS', 150000, 0, '2026-11-26T08:00:00.000Z'
            );

            INSERT INTO pla_contraparte (
                contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual,
                frecuencia_actualizacion_meses, ultima_actualizacion, desde, hasta
            ) VALUES
                (@cSocio, @pSocio, 'SOCIO', 'BAJO', 12, '2026-11-01', '2025-01-01', NULL),
                (@cOficial, @pOficial, 'EMPLEADO', 'BAJO', 12, '2026-11-01', '2025-01-01', NULL);

            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES
                (@orgGobId, 'GOBIERNO', 0, 'SOCIOS'),
                (@orgCumId, 'CUMPLIMIENTO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, fin,
                socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesGobId, @orgGobId, 'ORDINARIA', 'PRESENCIAL',
                '2025-01-15T15:00:00.000Z', '2025-01-15T17:00:00.000Z',
                20, 16, 1, 1
            ), (
                @sesCumId, @orgCumId, 'EXTRAORDINARIA', 'PRESENCIAL',
                '2026-11-26T10:00:00.000Z', '2026-11-26T11:00:00.000Z',
                5, 5, 1, 1
            );

            INSERT INTO gob_resolucion_organo (
                resolucion_id, sesion_id, numero, materia, texto,
                votos_favor, votos_contra, abstenciones, voto_secreto
            ) VALUES (
                @resId, @sesGobId, 'RES-D113-001', 'OTRA',
                'Designa oficial titular.', 16, 0, 0, 0
            );

            INSERT INTO pla_oficial_cumplimiento (
                oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                numero_calificacion_seps, fecha_calificacion, codigo_uafe, horas_capacitacion_pla
            ) VALUES (
                @oficialId, @cOficial, 'INTERNO', 'TITULAR', @resId,
                'SEPS-OC-2025-001', '2025-02-01', 'UAFE-001', 40
            );
            """,
            new
            {
                pSocio = personaSocioId.ToString("D"),
                pOficial = personaOficialId.ToString("D"),
                cSocio = contraparteSocioId.ToString("D"),
                cOficial = contraparteOficialId.ToString("D"),
                orgGobId = organoGobiernoId.ToString("D"),
                orgCumId = organoCumplimientoId.ToString("D"),
                sesGobId = sesionGobiernoId.ToString("D"),
                sesCumId = sesionComiteCumplimientoId.ToString("D"),
                resId = resolucionId.ToString("D"),
                oficialId = oficialVigenteId.ToString("D"),
            },
            tx);

        Guid? oficialSeparadoId = null;
        if (incluirOficialSeparado)
        {
            oficialSeparadoId = Guid.CreateVersion7();
            cn.Execute(
                """
                INSERT INTO pla_oficial_cumplimiento (
                    oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                    numero_calificacion_seps, fecha_calificacion, codigo_uafe, horas_capacitacion_pla, fecha_separacion
                ) VALUES (
                    @oficialSepId, @cOficial, 'INTERNO', 'TITULAR', @resId,
                    'SEPS-OC-2024-001', '2024-01-10', 'UAFE-000', 40, '2025-01-31'
                );
                """,
                new
                {
                    oficialSepId = oficialSeparadoId.Value.ToString("D"),
                    cOficial = contraparteOficialId.ToString("D"),
                    resId = resolucionId.ToString("D"),
                },
                tx);
        }

        tx.Commit();
        return new EscenarioSembrado(
            oficialUsuario,
            auditorUsuario,
            contraparteSocioId,
            oficialVigenteId,
            oficialSeparadoId,
            sesionGobiernoId,
            sesionComiteCumplimientoId);
    }

    private Guid SembrarAlerta(EscenarioSembrado esc, string estado, string? decision, string motivo)
    {
        var alertaId = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO pla_alerta_lavado (
                alerta_lavado_id, contraparte_id, senal_id, transaccion_id, fecha, monto,
                motivo, estado, analisis, fecha_revision, decision, oficial_id
            ) VALUES (
                @id, @contraparteId, @senalId, NULL, '2026-11-26', 1000000,
                @motivo, @estado, 'Análisis documentado.', '2026-11-26', @decision, @oficialId
            );
            """,
            new
            {
                id = alertaId.ToString("D"),
                contraparteId = esc.ContraparteSocioId.ToString("D"),
                senalId = SenalRechazoEfectivoMaximoId.ToString("D"),
                motivo,
                estado,
                decision,
                oficialId = esc.OficialVigenteId.ToString("D"),
            });
        return alertaId;
    }

    private static UsuarioSembrado CrearUsuarioConRol(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombreUsuario,
        string identificacion,
        Guid rolId,
        string permiso)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Prueba',
                '1990-02-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T08:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-11-26T09:00:00.000Z', '127.0.0.1', 'ESTACION-GERENCIA', 'EXITO', @huellaToken);

            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                usuarioId = usuarioId.ToString("D"),
                nombre = nombreUsuario,
                rolId = rolId.ToString("D"),
                usuarioSistema = UsuarioSistema.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                permiso,
            },
            tx);

        return new UsuarioSembrado(usuarioId, sesionId, nombreUsuario);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario, IReadOnlyList<string> roles) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, roles);

    private static void AssertCadenaIntegra(SqliteConnection conexion) =>
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

    private static IMessage CrearContratoD11(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato("D11." + nombre, valores);

    private static IMessage CrearContratoComun(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun." + nombre, valores);

    private static T LeerCampo<T>(IMessage mensaje, string campo)
    {
        var descriptor = mensaje.Descriptor.FindFieldByName(campo)
            ?? throw new InvalidOperationException($"No existe el campo '{campo}' en '{mensaje.Descriptor.FullName}'.");
        return (T)descriptor.Accessor.GetValue(mensaje);
    }

    private static async Task<IMessage> InvocarGrpc(
        PrevencionDeLavadoGrpc grpc,
        string metodoNombre,
        IMessage solicitud,
        ServerCallContext llamada)
    {
        var metodo = typeof(PrevencionDeLavadoGrpc).GetMethod(metodoNombre)!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, llamada])!;
        return (IMessage)await tarea;
    }

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed record EscenarioSembrado(
        UsuarioSembrado OficialUsuario,
        UsuarioSembrado AuditorUsuario,
        Guid ContraparteSocioId,
        Guid OficialVigenteId,
        Guid? OficialSeparadoId,
        Guid SesionGobiernoId,
        Guid SesionComiteCumplimientoId);

    private sealed class EntornoPrueba : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "SICAFIN.Pruebas";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.d11.v1.ServicioPrevencionDeLavado/ReportarRos";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore => _requestHeaders;
        protected override CancellationToken CancellationTokenCore => cancellationToken;
        protected override Metadata ResponseTrailersCore => _responseTrailers;
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => _authContext;

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
