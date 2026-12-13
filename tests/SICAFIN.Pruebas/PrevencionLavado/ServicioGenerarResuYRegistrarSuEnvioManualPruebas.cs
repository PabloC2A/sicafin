using Microsoft.Extensions.Time.Testing;
using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Modulos.PrevencionLavado;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-79")]
public sealed class ServicioGenerarResuYRegistrarSuEnvioManualPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;

    private static readonly Guid IdRolOficial = Guid.Parse("3907235b-8e5f-5c1a-9303-cf24aa7c4dbd");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid TipoTransfAhoId = Guid.Parse("65a22a78-da7b-5e77-8489-6456ac1f05ef");
    private static readonly Guid TipoNotaCreditoId = Guid.Parse("a06eaf0e-27a5-5f98-9541-e844d2b84687");
    private static readonly Guid ArticuloResuId = Guid.Parse("4f13bc79-cd9c-57fa-81b1-bc9732fca909");
    private static readonly Guid ArticuloNoResuId = Guid.Parse("60a4cda3-1397-5a01-9d40-b18bccd3d5ae");

    public ServicioGenerarResuYRegistrarSuEnvioManualPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-79/CA-1")]
    [Trait("Criterio", "SCRUM-79/CA-2")]
    [Trait("Criterio", "SCRUM-79/CA-5")]
    [Trait("Criterio", "SCRUM-79/CA-6")]
    [Trait("Criterio", "SCRUM-79/CA-9")]
    public async Task GenerarYRegistrarEnvioResu_FlujoPrincipal_IncluyeTransferenciasAjustaDiaHabilYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(anio: 2026, mes: 10, cerrarPeriodo: false);

        // Dos transacciones electrónicas del socio 1 en ventana de 30 días suman $10,000.00 (UMBRAL_RESU).
        var tx1 = SembrarTransaccion(esc.PeriodoCerradoId, esc.Socio1Id, TipoTransfAhoId, new DateOnly(2026, 10, 10), 600_000);
        var tx2 = SembrarTransaccion(esc.PeriodoCerradoId, esc.Socio1Id, TipoNotaCreditoId, new DateOnly(2026, 10, 25), 400_000);
        // Socio 2 queda por debajo del umbral ($5,000.00): no debe aparecer en RESU.
        SembrarTransaccion(esc.PeriodoCerradoId, esc.Socio2Id, TipoTransfAhoId, new DateOnly(2026, 10, 20), 500_000);

        var servicio = CrearServicio();
        using var sesionOficial = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarResuYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        // : mes abierto se rechaza.
        var rechazoAbierto = await servicio.GenerarResu(
            new GenerarResuComando(Guid.CreateVersion7(), esc.PeriodoCerradoId),
            ct);
        Assert.True(rechazoAbierto.EsFallo);
        Assert.Equal(ReporteResu.CodigoErrorPrecondicion, rechazoAbierto.Error.Codigo);

        CerrarPeriodo(esc.PeriodoCerradoId);

        // 2026-11-15 es domingo; sembramos feriado el lunes 2026-11-16 para verificar corrimiento al martes 2026-11-17.
        SembrarFeriado(new DateOnly(2026, 11, 16), "Feriado prueba RESU");

        var generado = await servicio.GenerarResu(
            new GenerarResuComando(Guid.CreateVersion7(), esc.PeriodoCerradoId),
            ct);
        Assert.True(generado.EsExito, generado.EsFallo ? generado.Error.Mensaje : string.Empty);
        Assert.False(generado.Valor.EsNoResu);
        Assert.Equal(ReporteResu.EstadoValidado, generado.Valor.Estado);
        Assert.Equal(1, generado.Valor.Version);
        Assert.Equal(2, generado.Valor.Registros);
        Assert.Equal(1_000_000L, generado.Valor.TotalReportadoCentavos);
        Assert.Equal(1_000_000L, generado.Valor.UmbralResuCentavos);
        Assert.Equal(30, generado.Valor.DiasAcumuladoUmbral);
        Assert.Equal(new DateOnly(2026, 11, 17), generado.Valor.FechaLimitePresentacion);
        Assert.Equal(ReporteResu.ModoEnvioManual, generado.Valor.ModoEnvio);
        Assert.Contains("\"conexion_uafe\":false", generado.Valor.ContenidoArchivo, StringComparison.Ordinal);
        Assert.Equal(64, generado.Valor.Sha256Archivo.Length);
        Assert.Contains(generado.Valor.Lineas, l => l.TransaccionId == tx1);
        Assert.Contains(generado.Valor.Lineas, l => l.TransaccionId == tx2);

        // Registra subida manual y acuse de aceptación.
        var enviado = await servicio.RegistrarEnvioResu(
            new RegistrarEnvioResuComando(
                Guid.CreateVersion7(),
                generado.Valor.ReporteEmitidoId,
                new DateOnly(2026, 11, 12),
                "UAFE-RESU-202610-001",
                Rechazado: false),
            ct);
        Assert.True(enviado.EsExito, enviado.EsFallo ? enviado.Error.Mensaje : string.Empty);
        Assert.Equal(ReporteResu.EstadoAceptado, enviado.Valor.Estado);
        Assert.Equal("UAFE-RESU-202610-001", enviado.Valor.AcuseRecibo);
        Assert.True(enviado.Valor.DentroDePlazo);
        Assert.Equal(new DateOnly(2026, 11, 17), enviado.Valor.FechaLimiteReemplazo);

        // el servicio no depende de HttpClient ni envía datos a la UAFE.
        Assert.DoesNotContain(
            typeof(ServicioGenerarResuYRegistrarSuEnvioManual).GetConstructors().SelectMany(static c => c.GetParameters()),
            static p => p.ParameterType == typeof(HttpClient));

        // Verifica persistencia y bitácora encadenada.
        using var cn = AbrirConexion();
        var conteoLineas = cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM rep_reporte_emitido_linea WHERE reporte_emitido_id = @id;",
            new { id = generado.Valor.ReporteEmitidoId.ToString("D") });
        Assert.Equal(2L, conteoLineas);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-79/CA-3")]
    [Trait("Criterio", "SCRUM-79/CA-5")]
    public async Task GenerarResu_SinOperacionesEnUmbral_RegistraConstanciaNoResuConPlazoDiasTermino()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(anio: 2026, mes: 10, cerrarPeriodo: false);
        SembrarTransaccion(esc.PeriodoCerradoId, esc.Socio1Id, TipoTransfAhoId, new DateOnly(2026, 10, 15), 250_000);
        CerrarPeriodo(esc.PeriodoCerradoId);

        // 2026-11-02 y 2026-11-03 ya constan como feriados nacionales en semilla (reg_feriado):
        // 10 días término desde 2026-10-31 (4,5,6, 9,10,11,12,13, 16,17) -> 2026-11-17.
        var servicio = CrearServicio();
        using var sesionOficial = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarResuYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        var resultado = await servicio.GenerarResu(
            new GenerarResuComando(Guid.CreateVersion7(), esc.PeriodoCerradoId),
            ct);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        Assert.True(resultado.Valor.EsNoResu);
        Assert.Equal(0, resultado.Valor.Registros);
        Assert.Empty(resultado.Valor.Lineas);
        Assert.Equal(new DateOnly(2026, 11, 17), resultado.Valor.FechaLimitePresentacion);
        Assert.StartsWith("NO_RESU_202610_v1", resultado.Valor.NombreArchivoSugerido, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-79/CA-4")]
    public async Task RegistrarRechazoPortalYReemplazar_CalculaVencimientoCorreccionYMarcaAnteriorReemplazada()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(anio: 2026, mes: 10, cerrarPeriodo: true);
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarResuYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        var v1 = await servicio.GenerarResu(new GenerarResuComando(Guid.CreateVersion7(), esc.PeriodoCerradoId), ct);
        Assert.True(v1.EsExito, v1.EsFallo ? v1.Error.Mensaje : string.Empty);

        // Portal rechaza el jueves 2026-11-05 -> 3 días término = martes 2026-11-10; reemplazo 2 días término = lunes 2026-11-09.
        var rechazado = await servicio.RegistrarEnvioResu(
            new RegistrarEnvioResuComando(
                Guid.CreateVersion7(),
                v1.Valor.ReporteEmitidoId,
                new DateOnly(2026, 11, 5),
                "ERROR-XML-014: formato de cédula inválido",
                Rechazado: true),
            ct);
        Assert.True(rechazado.EsExito, rechazado.EsFallo ? rechazado.Error.Mensaje : string.Empty);
        Assert.Equal(ReporteResu.EstadoRechazado, rechazado.Valor.Estado);
        Assert.Equal(new DateOnly(2026, 11, 10), rechazado.Valor.FechaLimiteCorreccion);
        Assert.Equal(new DateOnly(2026, 11, 9), rechazado.Valor.FechaLimiteReemplazo);

        // Genera versión 2 reemplazando v1 (dispara trg_rep_reporte_emitido__marca_reemplazada).
        var v2 = await servicio.GenerarResu(
            new GenerarResuComando(Guid.CreateVersion7(), esc.PeriodoCerradoId, v1.Valor.ReporteEmitidoId),
            ct);
        Assert.True(v2.EsExito, v2.EsFallo ? v2.Error.Mensaje : string.Empty);
        Assert.Equal(2, v2.Valor.Version);
        Assert.Equal(v1.Valor.ReporteEmitidoId, v2.Valor.ReemplazaEmisionId);
        Assert.Equal(ReporteResu.EstadoValidado, v2.Valor.Estado);

        using var cn = AbrirConexion();
        var estadoV1 = cn.ExecuteScalar<string>(
            "SELECT estado FROM rep_reporte_emitido WHERE reporte_emitido_id = @id;",
            new { id = v1.Valor.ReporteEmitidoId.ToString("D") });
        Assert.Equal(ReporteResu.EstadoReemplazado, estadoV1);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-79/CA-7")]
    public async Task DisparadoresSqlite_RechazosSeTraducenACodigosFuncionales()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(anio: 2026, mes: 10, cerrarPeriodo: false);
        var txId = SembrarTransaccion(esc.PeriodoCerradoId, esc.Socio1Id, TipoTransfAhoId, new DateOnly(2026, 10, 12), 1_200_000);
        CerrarPeriodo(esc.PeriodoCerradoId);

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarResuYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        var v1 = await servicio.GenerarResu(new GenerarResuComando(Guid.CreateVersion7(), esc.PeriodoCerradoId), ct);
        Assert.True(v1.EsExito, v1.EsFallo ? v1.Error.Mensaje : string.Empty);

        var traductor = new TraductorErrores();
        using var cn = AbrirConexion();

        // E-REP-001: agregar línea a emisión ya VALIDADO.
        var exRep001 = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO rep_reporte_emitido_linea (
                reporte_emitido_id, linea, tipo, transaccion_id, socio_id, valor, diferencia, umbral_aplicado
            ) VALUES (@id, 99, 'OPERACION', @txId, @socioId, 100000, 0, 1000000);
            """,
            new { id = v1.Valor.ReporteEmitidoId.ToString("D"), txId = txId.ToString("D"), socioId = esc.Socio1Id.ToString("D") }));
        Assert.Equal(CodigosError.Rep001, traductor.Traducir(exRep001).Codigo);

        // E-REP-004: transición inválida VALIDADO -> ACEPTADO directo.
        var exRep004 = Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE rep_reporte_emitido SET estado = 'ACEPTADO', enviado = '2026-11-05T00:00:00.000Z', acuse_recibo = 'X' WHERE reporte_emitido_id = @id;",
            new { id = v1.Valor.ReporteEmitidoId.ToString("D") }));
        Assert.Equal(CodigosError.Rep004, traductor.Traducir(exRep004).Codigo);

        // E-REP-008: reemplazo con versión incorrecta (version = 3 en vez de 2).
        var exRep008 = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO rep_reporte_emitido (
                reporte_emitido_id, clase, tipo, estructura_id, obligacion_id, periodo_contable_id,
                fecha_corte, version, reemplaza_emision_id, generado, elaborado_por, registros, es_carga_inicial, estado
            )
            SELECT @nuevoId, clase, tipo, estructura_id, obligacion_id, periodo_contable_id,
                   fecha_corte, 3, reporte_emitido_id, '2026-11-05T00:00:00.000Z', elaborado_por, 0, 0, 'GENERADO'
            FROM rep_reporte_emitido WHERE reporte_emitido_id = @id;
            """,
            new { nuevoId = Guid.CreateVersion7().ToString("D"), id = v1.Valor.ReporteEmitidoId.ToString("D") }));
        Assert.Equal(CodigosError.Rep008, traductor.Traducir(exRep008).Codigo);

        // E-DAT-001: prohibido borrado físico.
        var exDat001 = Assert.Throws<SqliteException>(() => cn.Execute(
            "DELETE FROM rep_reporte_emitido WHERE reporte_emitido_id = @id;",
            new { id = v1.Valor.ReporteEmitidoId.ToString("D") }));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exDat001).Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-79/CA-8")]
    public async Task ComandoRepetidoConMismoId_EsIdempotenteYRechazaConflictoDePayload()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(anio: 2026, mes: 10, cerrarPeriodo: true);
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarResuYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        var comandoId = Guid.CreateVersion7();
        var primero = await servicio.GenerarResu(new GenerarResuComando(comandoId, esc.PeriodoCerradoId), ct);
        var repetido = await servicio.GenerarResu(new GenerarResuComando(comandoId, esc.PeriodoCerradoId), ct);
        Assert.True(primero.EsExito, primero.EsFallo ? primero.Error.Mensaje : string.Empty);
        Assert.True(repetido.EsExito, repetido.EsFallo ? repetido.Error.Mensaje : string.Empty);
        Assert.Equal(primero.Valor.ReporteEmitidoId, repetido.Valor.ReporteEmitidoId);

        var conflicto = await servicio.GenerarResu(new GenerarResuComando(comandoId, Guid.CreateVersion7()), ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal(ServicioGenerarResuYRegistrarSuEnvioManual.CodigoErrorIdempotenciaConflicto, conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM rep_reporte_emitido;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-79/CA-10")]
    public async Task CambioDeParametrosNormativosVigentes_CambiaUmbralYPlazosSinCambiarCodigo()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(anio: 2026, mes: 10, cerrarPeriodo: false);
        SembrarTransaccion(esc.PeriodoCerradoId, esc.Socio1Id, TipoTransfAhoId, new DateOnly(2026, 10, 20), 600_000);
        CerrarPeriodo(esc.PeriodoCerradoId);

        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                UPDATE reg_parametro_normativo SET vigente_hasta = '2026-10-01' WHERE codigo = 'UMBRAL_RESU' AND vigente_hasta IS NULL;
                INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
                VALUES (@pUmbral, @artResu, 'UMBRAL_RESU', 500000, 'USD_CENTAVOS', '2026-10-02', '2026-10-02T00:00:00.000Z');

                UPDATE reg_parametro_normativo SET vigente_hasta = '2026-10-01' WHERE codigo = 'DIA_LIMITE_RESU' AND vigente_hasta IS NULL;
                INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
                VALUES (@pDia, @artResu, 'DIA_LIMITE_RESU', 20, 'DIA_DEL_MES', '2026-10-02', '2026-10-02T00:00:00.000Z');
                """,
                new
                {
                    pUmbral = Guid.CreateVersion7().ToString("D"),
                    pDia = Guid.CreateVersion7().ToString("D"),
                    artResu = ArticuloResuId.ToString("D"),
                });
        }

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.OficialUsuario, [ServicioGenerarResuYRegistrarSuEnvioManual.RolOficialCumplimiento]);

        var res = await servicio.GenerarResu(new GenerarResuComando(Guid.CreateVersion7(), esc.PeriodoCerradoId), ct);
        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);
        Assert.False(res.Valor.EsNoResu);
        Assert.Equal(500_000L, res.Valor.UmbralResuCentavos);
        Assert.Equal(new DateOnly(2026, 11, 20), res.Valor.FechaLimitePresentacion);

        // Verifica también cambio en DIA_LIMITE_NO_REPORTE para otro período cerrado sin operaciones.
        var periodoSinOps = SembrarPeriodoAdicional(esc.EjercicioId, mes: 9, cerrar: true);
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                UPDATE reg_parametro_normativo SET vigente_hasta = '2026-09-01' WHERE codigo = 'DIA_LIMITE_NO_REPORTE' AND vigente_hasta IS NULL;
                INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
                VALUES (@pNoRep, @artNoResu, 'DIA_LIMITE_NO_REPORTE', 5, 'DIAS_TERMINO', '2026-09-02', '2026-09-02T00:00:00.000Z');
                """,
                new
                {
                    pNoRep = Guid.CreateVersion7().ToString("D"),
                    artNoResu = ArticuloNoResuId.ToString("D"),
                });
        }

        var noResu = await servicio.GenerarResu(new GenerarResuComando(Guid.CreateVersion7(), periodoSinOps), ct);
        Assert.True(noResu.EsExito, noResu.EsFallo ? noResu.Error.Mensaje : string.Empty);
        Assert.True(noResu.Valor.EsNoResu);
        // 5 días término desde 2026-09-30 (miércoles) -> 2026-10-07.
        Assert.Equal(new DateOnly(2026, 10, 7), noResu.Valor.FechaLimitePresentacion);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-79/CA-11")]
    public async Task Auditor_SoloLecturaEvaluadora_ConsultaResuPeroRechazaEscrituraYGrpcRegistraModulo()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(anio: 2026, mes: 10, cerrarPeriodo: true);
        var servicio = CrearServicio();

        Guid reporteId;
        using (EstablecerSesion(esc.OficialUsuario, [ServicioGenerarResuYRegistrarSuEnvioManual.RolOficialCumplimiento]))
        {
            var gen = await servicio.GenerarResu(new GenerarResuComando(Guid.CreateVersion7(), esc.PeriodoCerradoId), ct);
            Assert.True(gen.EsExito, gen.EsFallo ? gen.Error.Mensaje : string.Empty);
            reporteId = gen.Valor.ReporteEmitidoId;
        }

        // Auditor puede consultar bajo reserva legal, pero NO generar ni registrar envío.
        using (EstablecerSesion(esc.AuditorUsuario, [ServicioGenerarResuYRegistrarSuEnvioManual.RolAuditor]))
        {
            var consulta = await servicio.ConsultarReportesResu(new ConsultarReportesResuConsulta(), ct);
            Assert.True(consulta.EsExito, consulta.EsFallo ? consulta.Error.Mensaje : string.Empty);
            Assert.Single(consulta.Valor);
            Assert.Equal(reporteId, consulta.Valor[0].ReporteEmitidoId);

            var intentoGenerar = await servicio.GenerarResu(new GenerarResuComando(Guid.CreateVersion7(), esc.PeriodoCerradoId), ct);
            Assert.True(intentoGenerar.EsFallo);
            Assert.Equal(ServicioGenerarResuYRegistrarSuEnvioManual.CodigoErrorAuditorSoloLectura, intentoGenerar.Error.Codigo);

            var intentoEnvio = await servicio.RegistrarEnvioResu(
                new RegistrarEnvioResuComando(Guid.CreateVersion7(), reporteId, new DateOnly(2026, 11, 5), "ACUSE-NO"),
                ct);
            Assert.True(intentoEnvio.EsFallo);
            Assert.Equal(ServicioGenerarResuYRegistrarSuEnvioManual.CodigoErrorAuditorSoloLectura, intentoEnvio.Error.Codigo);
        }

        // Verifica registro en DI (ModuloPrevencionDeLavado) y adaptador gRPC sin acoplar contratos en pruebas.
        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder().Build();
        new ModuloPrevencionDeLavado().RegistrarServicios(servicios, config);
        Assert.Contains(servicios, static s => s.ServiceType == typeof(IReporteResuRepositorio));
        Assert.Contains(servicios, static s => s.ServiceType == typeof(ServicioGenerarResuYRegistrarSuEnvioManual));

        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var mantenimiento = new ServicioMantenerListasFactoresYSenalesDeAlerta(
            ejecutor,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new ListaControlRepositorio(),
            new FactorRiesgoRepositorio(),
            new SenalAlertaRepositorio());

        var grpc = new PrevencionDeLavadoGrpc(mantenimiento, generarResu: servicio);
        using (EstablecerSesion(esc.OficialUsuario, [ServicioGenerarResuYRegistrarSuEnvioManual.RolOficialCumplimiento]))
        {
            var req = CrearContratoPrevencionLavado("ConsultarReportesResuSolicitud");
            var resp = await InvocarGrpc(grpc, "ConsultarReportesResu", req, new ContextoGrpcPrueba(ct));
            Assert.True(LeerCampo<bool>(resp, "exito"));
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

    private ServicioGenerarResuYRegistrarSuEnvioManual CrearServicio()
    {
        var fabrica = CrearFabrica();
        var sesion = new SesionActual();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var parametros = new ParametrosVigentes(new ConsultaSql(fabrica));
        return new ServicioGenerarResuYRegistrarSuEnvioManual(
            ejecutor,
            uow,
            new ReporteResuRepositorio(),
            parametros,
            new SesionUsuarioRepositorio(),
            sesion,
            traductor,
            new FakeTimeProvider(new DateTimeOffset(2026, 11, 4, 13, 0, 0, TimeSpan.Zero)));
    }

    private EscenarioSembrado SembrarEscenario(int anio, int mes, bool cerrarPeriodo)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var oficial = CrearUsuarioConRol(cn, tx, "oficial_resu", "1711111111", IdRolOficial, ServicioGenerarResuYRegistrarSuEnvioManual.PermisoGenerarResu);
        var auditor = CrearUsuarioConRol(cn, tx, "auditor_resu", "1722222222", IdRolAuditor, ServicioGenerarResuYRegistrarSuEnvioManual.PermisoGenerarResu);

        var socio1Id = CrearSocio(cn, tx, "1733333333", "SOC-RESU-01");
        var socio2Id = CrearSocio(cn, tx, "1744444444", "SOC-RESU-02");

        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicioId, @anio, 'ABIERTO');

            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado, cerrado_por, fecha_cierre)
            VALUES (@periodoId, @ejercicioId, @mes, @estado, @cerradoPor, @fechaCierre);
            """,
            new
            {
                ejercicioId = ejercicioId.ToString("D"),
                anio,
                periodoId = periodoId.ToString("D"),
                mes,
                estado = cerrarPeriodo ? "CERRADO" : "ABIERTO",
                cerradoPor = cerrarPeriodo ? UsuarioSistema.ToString("D") : null,
                fechaCierre = cerrarPeriodo ? "2026-11-01T00:00:00.000Z" : null,
            },
            tx);

        tx.Commit();
        return new EscenarioSembrado(oficial, auditor, socio1Id, socio2Id, ejercicioId, periodoId);
    }

    private Guid SembrarPeriodoAdicional(Guid ejercicioId, int mes, bool cerrar)
    {
        var periodoId = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado, cerrado_por, fecha_cierre)
            VALUES (@periodoId, @ejercicioId, @mes, @estado, @cerradoPor, @fechaCierre);
            """,
            new
            {
                periodoId = periodoId.ToString("D"),
                ejercicioId = ejercicioId.ToString("D"),
                mes,
                estado = cerrar ? "CERRADO" : "ABIERTO",
                cerradoPor = cerrar ? UsuarioSistema.ToString("D") : null,
                fechaCierre = cerrar ? "2026-10-01T00:00:00.000Z" : null,
            });
        return periodoId;
    }

    private void CerrarPeriodo(Guid periodoId)
    {
        using var cn = AbrirConexion();
        cn.Execute(
            """
            UPDATE con_periodo_contable
            SET estado = 'CERRADO', cerrado_por = @usuarioSistema, fecha_cierre = '2026-11-01T00:00:00.000Z'
            WHERE periodo_contable_id = @periodoId;
            """,
            new { periodoId = periodoId.ToString("D"), usuarioSistema = UsuarioSistema.ToString("D") });
    }

    private void SembrarFeriado(DateOnly fecha, string nombre)
    {
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde)
            VALUES (@id, @fecha, @nombre, 'NACIONAL', '2025-01-01');
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                nombre,
            });
    }

    private Guid SembrarTransaccion(
        Guid periodoId,
        Guid socioId,
        Guid tipoId,
        DateOnly fechaContable,
        long valorCentavos)
    {
        var asientoId = Guid.CreateVersion7();
        var txId = Guid.CreateVersion7();
        var fechaTexto = fechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro
            ) VALUES (
                @asientoId, @numeroAsiento, @periodoId, @fecha, 'DIARIO', 'AUTOMATICO',
                'Transacción sembrada prueba RESU', @valor, @valor, 'BORRADOR',
                @usuarioSistema, NULL, @hashAsiento
            );

            INSERT INTO con_asiento_detalle (
                detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia
            ) VALUES
                (@d1, @asientoId, @ctaDebe, @socioId, @valor, 0, 'Debe'),
                (@d2, @asientoId, @ctaHaber, @socioId, 0, @valor, 'Haber');

            UPDATE con_asiento_contable
            SET estado = 'APROBADO', aprobado_por = @usuarioSistema
            WHERE asiento_id = @asientoId;

            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                reversa_de_id, motivo_reverso, registrado_por, aprobado_por, asiento_id, hash_registro
            ) VALUES (
                @txId, @comprobante, NULL, @tipoId, @socioId, NULL,
                'DOC-RESU', @fecha, @fechaHora, @valor, 'V',
                NULL, NULL, @usuarioSistema, NULL, @asientoId, @hashTx
            );
            """,
            new
            {
                asientoId = asientoId.ToString("D"),
                numeroAsiento = "ASI-" + asientoId.ToString("N")[^12..],
                periodoId = periodoId.ToString("D"),
                fecha = fechaTexto,
                valor = valorCentavos,
                usuarioSistema = UsuarioSistema.ToString("D"),
                hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoId.ToByteArray())),
                d1 = Guid.CreateVersion7().ToString("D"),
                d2 = Guid.CreateVersion7().ToString("D"),
                ctaDebe = SemillaContablePrueba.CuentaEfectivo110105.ToString("D"),
                ctaHaber = SemillaContablePrueba.CuentaDepositosAhorro210135.ToString("D"),
                socioId = socioId.ToString("D"),
                txId = txId.ToString("D"),
                comprobante = "CMP-" + txId.ToString("N")[^12..],
                tipoId = tipoId.ToString("D"),
                fechaHora = fechaTexto + "T10:00:00.000Z",
                hashTx = Convert.ToHexStringLower(SHA256.HashData(txId.ToByteArray())),
            },
            tx);
        tx.Commit();
        return txId;
    }

    private static Guid CrearSocio(SqliteConnection cn, SqliteTransaction tx, string identificacion, string numeroSocio)
    {
        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Socio', 'Prueba',
                '1988-05-12', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-01-10T08:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaId, @numeroSocio, '2024-01-15', 'ACTIVO', 0);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                socioId = socioId.ToString("D"),
                numeroSocio,
            },
            tx);
        return socioId;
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
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-10-01T08:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-11-01T09:00:00.000Z', '127.0.0.1', 'ESTACION-GERENCIA', 'EXITO', @huellaToken);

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

    private static IMessage CrearContratoPrevencionLavado(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato("PrevencionLavado." + nombre, valores);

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
        Guid Socio1Id,
        Guid Socio2Id,
        Guid EjercicioId,
        Guid PeriodoCerradoId);

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.prevencion_lavado.v1.ServicioPrevencionDeLavado/ConsultarReportesResu";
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
