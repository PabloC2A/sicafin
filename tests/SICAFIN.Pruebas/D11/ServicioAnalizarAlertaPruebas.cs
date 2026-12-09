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
using SICAFIN.Dominio.AuditoriaInterna;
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
[Trait("Historia", "SCRUM-90")]
public sealed class ServicioAnalizarAlertaPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    private static readonly Guid IdRolOficial = Guid.Parse("3907235b-8e5f-5c1a-9303-cf24aa7c4dbd");
    private static readonly Guid IdRolRepresentanteLegal = Guid.Parse("4c87f77b-deed-55a2-ac01-f70f80e03581");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid SenalRechazoEfectivoMaximoId = Guid.Parse("f973cade-c36e-505c-9849-6ae29eedfc74");

    public ServicioAnalizarAlertaPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-90/CA-1")]
    [Trait("Criterio", "SCRUM-90/CA-5")]
    public async Task CerrarAlerta_FlujoPrincipalYDecisiones_CierraAlertaSinRetenerFondosYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaReportar = SembrarAlerta(esc, Dinero.DeDolares(10_000m).Centavos, "Supera efectivo máximo.");
        var alertaDescartar = SembrarAlerta(esc, Dinero.DeDolares(5_500m).Centavos, "Operación inusual descartada.");
        var alertaSeguimiento = SembrarAlerta(esc, Dinero.DeDolares(6_200m).Centavos, "Requiere monitoreo continuo.");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioAnalizarAlerta.RolOficialCumplimiento]);

        var rev = await servicio.RevisarAlerta(
            new RevisarAlertaComando(Guid.CreateVersion7(), alertaReportar, "Se verifican soportes; persiste inusualidad."),
            ct);
        Assert.True(rev.EsExito, rev.EsFallo ? rev.Error.Mensaje : string.Empty);
        Assert.Equal(AlertaLavado.EstadoRevisada, rev.Valor.Estado);

        var cierreReportar = await servicio.CerrarAlerta(
            new CerrarAlertaComando(
                Guid.CreateVersion7(),
                alertaReportar,
                AlertaLavado.DecisionReportar,
                "Criterio de cumplimiento: reportar ROS a la UAFE."),
            ct);
        Assert.True(cierreReportar.EsExito, cierreReportar.EsFallo ? cierreReportar.Error.Mensaje : string.Empty);
        Assert.Equal(AlertaLavado.EstadoCerrada, cierreReportar.Valor.Estado);
        Assert.Equal(AlertaLavado.DecisionReportar, cierreReportar.Valor.Decision);
        Assert.Equal(FechaOperativaSemilla, cierreReportar.Valor.FechaRevision);
        Assert.Equal(5, cierreReportar.Valor.PlazoRosDiasTermino);

        // Cierre directo desde PENDIENTE con DESCARTAR y SEGUIMIENTO.
        var cierreDescartar = await servicio.CerrarAlerta(
            new CerrarAlertaComando(Guid.CreateVersion7(), alertaDescartar, AlertaLavado.DecisionDescartar, "Respaldo de venta verificado."),
            ct);
        Assert.True(cierreDescartar.EsExito);
        Assert.Equal(AlertaLavado.DecisionDescartar, cierreDescartar.Valor.Decision);
        Assert.Null(cierreDescartar.Valor.PlazoRosDiasTermino);

        var cierreSeguimiento = await servicio.CerrarAlerta(
            new CerrarAlertaComando(Guid.CreateVersion7(), alertaSeguimiento, AlertaLavado.DecisionSeguimiento, "Monitorear depósitos del trimestre."),
            ct);
        Assert.True(cierreSeguimiento.EsExito);
        Assert.Equal(AlertaLavado.DecisionSeguimiento, cierreSeguimiento.Valor.Decision);

        // Una alerta cerrada no admite nuevas revisiones ni cierres.
        var reabrir = await servicio.RevisarAlerta(
            new RevisarAlertaComando(Guid.CreateVersion7(), alertaReportar, "Intento posterior."),
            ct);
        Assert.True(reabrir.EsFallo);
        Assert.Equal(AlertaLavado.CodigoErrorEstado, reabrir.Error.Codigo);

        using var cn = AbrirConexion();
        var fila = cn.QuerySingle<(string Estado, string Decision, string Analisis, string FechaRevision)>(
            "SELECT estado, decision, analisis, fecha_revision FROM pla_alerta_lavado WHERE alerta_lavado_id = @id;",
            new { id = alertaReportar.ToString("D") });
        Assert.Equal(AlertaLavado.EstadoCerrada, fila.Estado);
        Assert.Equal(AlertaLavado.DecisionReportar, fila.Decision);
        Assert.Equal("2026-11-26", fila.FechaRevision);

        // N-09: cero retenciones o bloqueos automáticos de fondos.
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_bloqueo_ahorro;"));

        // CA-5: bitácora encadenada con la sesión del oficial.
        var eventosUpdate = cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM aud_bitacora_auditoria
            WHERE tabla = 'pla_alerta_lavado'
              AND registro_id = @id
              AND accion = 'UPDATE'
              AND sesion_usuario_id = @sesionId;
            """,
            new { id = alertaReportar.ToString("D"), sesionId = esc.OficialUsuario.SesionId.ToString("D") });
        Assert.Equal(2L, eventosUpdate);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-90/CA-2")]
    public async Task RevisarAlerta_Flujo3aMasInformacion_QuedaRevisadaSinDecision()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, Dinero.DeDolares(7_000m).Centavos, "Fraccionamiento en revisión.");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioAnalizarAlerta.RolOficialCumplimiento]);

        var res = await servicio.RevisarAlerta(
            new RevisarAlertaComando(Guid.CreateVersion7(), alertaId, "Se solicitan facturas y estado de cuenta al socio."),
            ct);

        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);
        Assert.Equal(AlertaLavado.EstadoRevisada, res.Valor.Estado);
        Assert.Null(res.Valor.Decision);
        Assert.Equal(FechaOperativaSemilla, res.Valor.FechaRevision);

        using var cn = AbrirConexion();
        var fila = cn.QuerySingle<(string Estado, string? Decision, string Analisis)>(
            "SELECT estado, decision, analisis FROM pla_alerta_lavado WHERE alerta_lavado_id = @id;",
            new { id = alertaId.ToString("D") });
        Assert.Equal(AlertaLavado.EstadoRevisada, fila.Estado);
        Assert.Null(fila.Decision);
        Assert.Contains("facturas", fila.Analisis, StringComparison.Ordinal);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-90/CA-3")]
    public async Task DisparadorOficialVigenteYErroresServicio_SeTraducenACodigoFuncionalSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialSeparado: true);

        using (var cn = AbrirConexion())
        {
            using var txDirecta = cn.BeginTransaction(deferred: false);
            var sqlEx = Assert.Throws<SqliteException>(() => cn.Execute(
                """
                INSERT INTO pla_alerta_lavado (
                    alerta_lavado_id, contraparte_id, senal_id, transaccion_id, fecha, monto, motivo, estado, oficial_id
                ) VALUES (
                    @id, @contraparteId, @senalId, NULL, '2026-11-26', 500000, 'Disparador E-PLA-001', 'PENDIENTE', @oficialSeparado
                );
                """,
                new
                {
                    id = Guid.CreateVersion7().ToString("D"),
                    contraparteId = esc.ContraparteSocioId.ToString("D"),
                    senalId = SenalRechazoEfectivoMaximoId.ToString("D"),
                    oficialSeparado = esc.OficialSeparadoId!.Value.ToString("D"),
                },
                txDirecta));

            var error = new TraductorErrores().Traducir(sqlEx);
            Assert.Equal(TipoError.Funcional, error.Tipo);
            Assert.Equal("E-PLA-001", error.Codigo);
            Assert.DoesNotContain("SQLite Error", error.Mensaje, StringComparison.OrdinalIgnoreCase);
            txDirecta.Rollback();
        }

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioAnalizarAlerta.RolOficialCumplimiento]);

        var noEncontrada = await servicio.CerrarAlerta(
            new CerrarAlertaComando(Guid.CreateVersion7(), Guid.CreateVersion7(), AlertaLavado.DecisionDescartar, "Obs"),
            ct);
        Assert.True(noEncontrada.EsFallo);
        Assert.Equal(ServicioAnalizarAlerta.CodigoErrorAlertaNoEncontrada, noEncontrada.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-90/CA-4")]
    public async Task ComandoRepetido_DevuelveResultadoOriginalYDetectaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, Dinero.DeDolares(8_000m).Centavos, "Alerta para idempotencia.");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioAnalizarAlerta.RolOficialCumplimiento]);

        var cmdId = Guid.CreateVersion7();
        var cmd = new CerrarAlertaComando(cmdId, alertaId, AlertaLavado.DecisionSeguimiento, "Seguimiento trimestral.");

        var primero = await servicio.CerrarAlerta(cmd, ct);
        Assert.True(primero.EsExito, primero.EsFallo ? primero.Error.Mensaje : string.Empty);

        var repetido = await servicio.CerrarAlerta(cmd, ct);
        Assert.True(repetido.EsExito);
        Assert.Equal(primero.Valor, repetido.Valor);

        var conflicto = await servicio.CerrarAlerta(cmd with { Decision = AlertaLavado.DecisionDescartar }, ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal(ServicioAnalizarAlerta.CodigoErrorIdempotenciaConflicto, conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        var updates = cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'pla_alerta_lavado' AND registro_id = @id AND accion = 'UPDATE';",
            new { id = alertaId.ToString("D") });
        Assert.Equal(1L, updates);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-90/CA-6")]
    public async Task SuplenciaTemporalVigente_RepresentanteLegalAnalizaYCierraAlertaSinBloqueoPorTitular()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, Dinero.DeDolares(11_000m).Centavos, "Alerta atendida durante ausencia del titular.");
        SembrarSuplenciaRepresentanteLegal(esc.RepresentanteLegalUsuario, "2026-11-26", "2027-01-07", "VIGENTE");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.RepresentanteLegalUsuario, ["REPRESENTANTE_LEGAL", ServicioAnalizarAlerta.RolOficialCumplimiento]);

        var consulta = await servicio.ConsultarAlertas(new ConsultarAlertasConsulta(Estado: AlertaLavado.EstadoPendiente), ct);
        Assert.True(consulta.EsExito, consulta.EsFallo ? consulta.Error.Mensaje : string.Empty);
        Assert.Contains(consulta.Valor, a => a.AlertaLavadoId == alertaId);

        var rev = await servicio.RevisarAlerta(
            new RevisarAlertaComando(Guid.CreateVersion7(), alertaId, "Revisión ejecutada en suplencia temporal vigente."),
            ct);
        Assert.True(rev.EsExito, rev.EsFallo ? rev.Error.Mensaje : string.Empty);

        var cierre = await servicio.CerrarAlerta(
            new CerrarAlertaComando(Guid.CreateVersion7(), alertaId, AlertaLavado.DecisionReportar, "Se eleva ROS durante suplencia."),
            ct);
        Assert.True(cierre.EsExito, cierre.EsFallo ? cierre.Error.Mensaje : string.Empty);
        Assert.Equal(AlertaLavado.EstadoCerrada, cierre.Valor.Estado);
        Assert.Equal(esc.OficialVigenteId, cierre.Valor.OficialId);

        using var cn = AbrirConexion();
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-90/CA-7")]
    public async Task SuplenciaVencidaOCerradaAnticipadamente_RepresentanteLegalPierdeFacultadAutomaticamente()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, Dinero.DeDolares(9_500m).Centavos, "Alerta tras vencimiento de suplencia.");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.RepresentanteLegalUsuario, ["REPRESENTANTE_LEGAL"]);

        // 1. Vencimiento automático: suplencia registrada con término ya vencido antes de la fecha operativa 2026-11-26.
        SembrarSuplenciaRepresentanteLegal(esc.RepresentanteLegalUsuario, "2026-10-15", "2026-11-20", "VIGENTE");

        var vencida = await servicio.RevisarAlerta(
            new RevisarAlertaComando(Guid.CreateVersion7(), alertaId, "Intento tras vencer el término de la suplencia."),
            ct);
        Assert.True(vencida.EsFallo);
        Assert.Equal(ServicioAnalizarAlerta.CodigoErrorPermiso, vencida.Error.Codigo);

        // 2. Cierre anticipado con cierre atómico de aud_usuario_rol.hasta.
        var previa = SesionDePrueba;
        SesionDePrueba = esc.RepresentanteLegalUsuario.SesionId;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);
            var nuevaSuplenciaId = Guid.CreateVersion7();
            cn.Execute(
                """
                UPDATE aud_suplencia_rol
                SET estado = 'FINALIZADA', cerrado_por = @rep, fecha_cierre = '2026-11-20'
                WHERE usuario_suplente_id = @rep AND estado = 'VIGENTE';

                INSERT INTO aud_suplencia_rol (
                    suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
                    desde, hasta, motivo, estado, registrado_por
                ) VALUES (
                    @sid, @rep, @rolTitular, @rolOc,
                    '2026-11-26', '2027-01-07', 'Suplencia cerrada anticipadamente.', 'VIGENTE', @rep
                );

                UPDATE aud_usuario_rol
                SET desde = '2026-11-26', hasta = '2026-11-26', asignado_por = @rep
                WHERE usuario_id = @rep AND rol_id = @rolOc;

                UPDATE aud_suplencia_rol
                SET estado = 'FINALIZADA', cerrado_por = @rep, fecha_cierre = '2026-11-26'
                WHERE suplencia_rol_id = @sid;
                """,
                new
                {
                    sid = nuevaSuplenciaId.ToString("D"),
                    rep = esc.RepresentanteLegalUsuario.UsuarioId.ToString("D"),
                    rolTitular = IdRolRepresentanteLegal.ToString("D"),
                    rolOc = IdRolOficial.ToString("D"),
                },
                tx);
            tx.Commit();
        }
        finally
        {
            SesionDePrueba = previa;
        }

        var cerradaAnticipada = await servicio.CerrarAlerta(
            new CerrarAlertaComando(Guid.CreateVersion7(), alertaId, AlertaLavado.DecisionDescartar, "Intento tras cierre anticipado."),
            ct);
        Assert.True(cerradaAnticipada.EsFallo);
        Assert.Equal(ServicioAnalizarAlerta.CodigoErrorPermiso, cerradaAnticipada.Error.Codigo);

        using var cnCheck = AbrirConexion();
        Assert.Equal(
            AlertaLavado.EstadoPendiente,
            cnCheck.ExecuteScalar<string>("SELECT estado FROM pla_alerta_lavado WHERE alerta_lavado_id = @id;", new { id = alertaId.ToString("D") }));
        AssertCadenaIntegra(cnCheck);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-90/CA-8")]
    public async Task RolAuditor_ConsultaSoloLecturaPeroRechazaTodaEscrituraConAuditorSoloLectura()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, Dinero.DeDolares(12_000m).Centavos, "Alerta evaluada por auditoría.");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.AuditorUsuario, [ServicioAnalizarAlerta.RolAuditor]);

        var lectura = await servicio.ConsultarAlertas(new ConsultarAlertasConsulta(), ct);
        Assert.True(lectura.EsExito, lectura.EsFallo ? lectura.Error.Mensaje : string.Empty);
        Assert.Contains(lectura.Valor, a => a.AlertaLavadoId == alertaId);

        var rev = await servicio.RevisarAlerta(
            new RevisarAlertaComando(Guid.CreateVersion7(), alertaId, "Auditor intentando revisar."),
            ct);
        Assert.True(rev.EsFallo);
        Assert.Equal(ServicioAnalizarAlerta.CodigoErrorAuditorSoloLectura, rev.Error.Codigo);

        foreach (var decision in new[] { AlertaLavado.DecisionDescartar, AlertaLavado.DecisionSeguimiento, AlertaLavado.DecisionReportar })
        {
            var cierre = await servicio.CerrarAlerta(
                new CerrarAlertaComando(Guid.CreateVersion7(), alertaId, decision, "Auditor intentando cerrar."),
                ct);
            Assert.True(cierre.EsFallo);
            Assert.Equal(ServicioAnalizarAlerta.CodigoErrorAuditorSoloLectura, cierre.Error.Codigo);
        }

        using var cn = AbrirConexion();
        Assert.Equal(
            AlertaLavado.EstadoPendiente,
            cn.ExecuteScalar<string>("SELECT estado FROM pla_alerta_lavado WHERE alerta_lavado_id = @id;", new { id = alertaId.ToString("D") }));
        Assert.Equal(
            0L,
            cn.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'pla_alerta_lavado' AND registro_id = @id AND accion = 'UPDATE';",
                new { id = alertaId.ToString("D") }));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-90/CA-1")]
    [Trait("Criterio", "SCRUM-90/CA-8")]
    public async Task AdaptadorGrpcYModuloDI_TraducenRevisarCerrarYConsultarAlertas()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var alertaId = SembrarAlerta(esc, Dinero.DeDolares(10_500m).Centavos, "Alerta vía gRPC.");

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

        await using var sp = servicios.BuildServiceProvider();
        using var scope = sp.CreateScope();
        var analizar = scope.ServiceProvider.GetRequiredService<ServicioAnalizarAlerta>();
        var mantenimiento = scope.ServiceProvider.GetRequiredService<ServicioMantenerListasFactoresYSenalesDeAlerta>();
        var grpc = new PrevencionDeLavadoGrpc(mantenimiento, analizarAlerta: analizar);
        var llamada = new ContextoGrpcPrueba(ct);

        using (EstablecerSesion(esc.OficialUsuario, [ServicioAnalizarAlerta.RolOficialCumplimiento]))
        {
            var solRev = CrearContratoD11(
                "RevisarAlertaSolicitud",
                ("comando_id", CrearContratoComun("ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("alerta_lavado_id", alertaId.ToString("D")),
                ("analisis", "Revisión vía contrato gRPC."));
            var respRev = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.RevisarAlerta), solRev, llamada);
            Assert.True(LeerCampo<bool>(respRev, "exito"));
            Assert.Equal(AlertaLavado.EstadoRevisada, LeerCampo<string>(respRev, "estado"));

            var solCerrar = CrearContratoD11(
                "CerrarAlertaSolicitud",
                ("comando_id", CrearContratoComun("ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("alerta_lavado_id", alertaId.ToString("D")),
                ("decision", 3),
                ("analisis", "Reportar a UAFE vía contrato gRPC."));
            var respCerrar = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.CerrarAlerta), solCerrar, llamada);
            Assert.True(LeerCampo<bool>(respCerrar, "exito"));
            Assert.Equal(AlertaLavado.EstadoCerrada, LeerCampo<string>(respCerrar, "estado"));
            Assert.Equal(AlertaLavado.DecisionReportar, LeerCampo<string>(respCerrar, "decision"));
            Assert.Equal(5, LeerCampo<int>(respCerrar, "plazo_ros_dias_termino"));
        }

        using (EstablecerSesion(esc.AuditorUsuario, [ServicioAnalizarAlerta.RolAuditor]))
        {
            var solCons = CrearContratoD11("ConsultarAlertasLavadoSolicitud", ("estado", AlertaLavado.EstadoCerrada));
            var respCons = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.ConsultarAlertasLavado), solCons, llamada);
            Assert.True(LeerCampo<bool>(respCons, "exito"));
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

    private ServicioAnalizarAlerta CrearServicio()
    {
        var fabrica = CrearFabrica();
        var sesion = new SesionActual();
        var traductor = new TraductorErrores();
        var unidad = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(unidad, traductor);
        var parametros = new ParametrosVigentes(new ConsultaSql(fabrica));
        return new ServicioAnalizarAlerta(
            ejecutor,
            unidad,
            new AlertaLavadoRepositorio(),
            parametros,
            new SesionUsuarioRepositorio(),
            sesion,
            traductor);
    }

    private EscenarioSembrado SembrarEscenario(bool incluirOficialSeparado = false)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var oficialUsuario = CrearUsuarioConRol(cn, tx, "oficial.d112", "1710000011", IdRolOficial, ServicioAnalizarAlerta.PermisoAnalizarAlerta);
        var repLegalUsuario = CrearUsuarioConRol(cn, tx, "replegal.d112", "1710000022", IdRolRepresentanteLegal, permiso: null);
        var auditorUsuario = CrearUsuarioConRol(cn, tx, "auditor.d112", "1710000033", IdRolAuditor, ServicioAnalizarAlerta.PermisoAnalizarAlerta);

        var personaSocioId = Guid.CreateVersion7();
        var contraparteSocioId = Guid.CreateVersion7();
        var personaOficialId = Guid.CreateVersion7();
        var contraparteOficialId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var sesionOrganoId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var oficialVigenteId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pSocio, 'N', 'C', '0912345678', 'María', 'Quispe',
                '1988-07-15', 'F', 'CASADO', 'ECU', 'ECU', 'SECUNDARIA',
                'AGRICULTOR', 'AGRICULTURA', 60000, 0, '2026-11-26T08:00:00.000Z'
            ), (
                @pOficial, 'N', 'C', '0923456789', 'Carlos', 'Paredes',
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
            VALUES (@organoId, 'GOBIERNO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, fin,
                socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesionOrgId, @organoId, 'ORDINARIA', 'PRESENCIAL',
                '2025-01-15T15:00:00.000Z', '2025-01-15T17:00:00.000Z',
                20, 16, 1, 1
            );

            INSERT INTO gob_resolucion_organo (
                resolucion_id, sesion_id, numero, materia, texto,
                votos_favor, votos_contra, abstenciones, voto_secreto
            ) VALUES (
                @resId, @sesionOrgId, 'RES-D112-001', 'OTRA',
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
                organoId = organoId.ToString("D"),
                sesionOrgId = sesionOrganoId.ToString("D"),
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
            repLegalUsuario,
            auditorUsuario,
            contraparteSocioId,
            oficialVigenteId,
            oficialSeparadoId);
    }

    private Guid SembrarAlerta(EscenarioSembrado esc, long montoCentavos, string motivo)
    {
        var alertaId = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO pla_alerta_lavado (
                alerta_lavado_id, contraparte_id, senal_id, transaccion_id, fecha, monto, motivo, estado, oficial_id
            ) VALUES (
                @id, @contraparteId, @senalId, NULL, '2026-11-26', @monto, @motivo, 'PENDIENTE', @oficialId
            );
            """,
            new
            {
                id = alertaId.ToString("D"),
                contraparteId = esc.ContraparteSocioId.ToString("D"),
                senalId = SenalRechazoEfectivoMaximoId.ToString("D"),
                monto = montoCentavos,
                motivo,
                oficialId = esc.OficialVigenteId.ToString("D"),
            });
        return alertaId;
    }

    private Guid SembrarSuplenciaRepresentanteLegal(UsuarioSembrado representanteLegal, string desde, string hasta, string estado)
    {
        var suplenciaId = Guid.CreateVersion7();
        var previa = SesionDePrueba;
        SesionDePrueba = representanteLegal.SesionId;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);
            cn.Execute(
                """
                INSERT INTO aud_suplencia_rol (
                    suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
                    desde, hasta, motivo, estado, registrado_por
                ) VALUES (
                    @suplenciaId, @usuarioId, @rolTitular, @rolSuplido,
                    @desde, @hasta, 'Ausencia temporal del oficial de cumplimiento titular (SEPS-2025-0174 Art. 25).', @estado, @usuarioId
                );

                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@usuarioId, @rolSuplido, @desde, @hasta, @usuarioId);
                """,
                new
                {
                    suplenciaId = suplenciaId.ToString("D"),
                    usuarioId = representanteLegal.UsuarioId.ToString("D"),
                    rolTitular = IdRolRepresentanteLegal.ToString("D"),
                    rolSuplido = IdRolOficial.ToString("D"),
                    desde,
                    hasta,
                    estado,
                },
                tx);
            tx.Commit();
        }
        finally
        {
            SesionDePrueba = previa;
        }

        return suplenciaId;
    }

    private static UsuarioSembrado CrearUsuarioConRol(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombreUsuario,
        string identificacion,
        Guid rolId,
        string? permiso)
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
            },
            tx);

        if (!string.IsNullOrWhiteSpace(permiso))
        {
            cn.Execute(
                """
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES (@rolId, @permiso, 0);
                """,
                new { rolId = rolId.ToString("D"), permiso },
                tx);
        }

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
        UsuarioSembrado RepresentanteLegalUsuario,
        UsuarioSembrado AuditorUsuario,
        Guid ContraparteSocioId,
        Guid OficialVigenteId,
        Guid? OficialSeparadoId);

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

        protected override string MethodCore => "/sicafin.d11.v1.ServicioPrevencionDeLavado/AnalizarAlerta";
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
