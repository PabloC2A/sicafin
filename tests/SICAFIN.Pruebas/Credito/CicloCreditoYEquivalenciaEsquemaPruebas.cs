using System.Globalization;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Credito;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.Credito;

/// <summary>
/// Pruebas reales contra SQLite3MC (v16) que certifican mediante interfaces públicas de aplicación y gRPC:
/// 1) Ciclo completo con rol personalizado (<c>RESPONSABLE_FINANCIERO</c>), sin manual PLA ni gobierno:
///    Presentación -> Autorización externa -> Rechazo sin análisis ni expediente ->
///    Adjuntar documento -> Análisis de capacidad de pago (INGRESADA -> EN_ANALISIS) ->
///    Rechazo por sobreendeudamiento sin justificación -> Aprobación externa con observación conservada ->
///    Conflicto de idempotencia al cambiar decisión/autorización -> Rechazo doble aprobación ->
///    Concesión con tasa del producto -> Rechazo doble concesión.
/// 2) Rechazo del RPC <c>ResolverSolicitudConAutorizacionExterna</c> cuando se omite la decisión.
/// 3) Exclusividad estricta (XOR) entre <c>version_manual_id</c> y <c>version_politica_id</c>.
/// 4) Evolución cifrada <c>v14 -> v16</c> y <c>v15-anterior -> v16</c>, más aborto atómico sin pérdida de datos
///    cuando una base v15 contiene una solicitud ambigua con manual y política simultáneos.
/// </summary>
public sealed class CicloCreditoYEquivalenciaEsquemaPruebas : BaseDePrueba
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 14, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly Guid IdCuentaActivo = Guid.Parse("a5059515-9d9b-5a35-8445-67e76b4581fa");
    private static readonly Guid IdPoliticaRetencionSemilla = Guid.Parse("01920000-0000-7000-8000-0000000000b1");

    public CicloCreditoYEquivalenciaEsquemaPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task CicloCompletoDeCreditoConRolPersonalizado_SinGobiernoNiManualPla_RespetaMaquinaEstadosIdempotenciaYObservaciones()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = await PrepararEscenarioSinGobiernoNiManualAsync(registrarPoliticaCredito: true, ct);
        var servicios = CrearServiciosCredito();

        using var ambito = SesionActual.Establecer(
            escenario.UsuarioId,
            "responsable.financiero.custom",
            escenario.SesionId,
            ["RESPONSABLE_FINANCIERO"]);

        // 1. Presentar solicitud sin manual PLA ni órganos de gobierno
        var respSolicitud = await servicios.RecibirSolicitud.PresentarSolicitudParaServicio(
            new PresentarSolicitudComando(
                Guid.CreateVersion7(),
                escenario.SocioId,
                escenario.ProductoId,
                250_000L,
                12,
                "Capital de trabajo para actividad comercial",
                45_000L,
                "Archivador V16 - Caja 1"),
            ct);

        Assert.True(respSolicitud.Exito, respSolicitud.Error?.Mensaje);
        var dtoSolicitud = Assert.IsType<SolicitudCreditoRecibidaDto>(respSolicitud.Datos);
        Assert.Null(dtoSolicitud.VersionManualId);
        Assert.Equal(escenario.VersionPoliticaId, dtoSolicitud.VersionPoliticaId);
        Assert.Equal("INGRESADA", dtoSolicitud.EstadoSolicitud);
        Assert.Equal("INCOMPLETO", dtoSolicitud.EstadoExpediente);
        var requisitoObligatorio = Assert.Single(dtoSolicitud.DocumentosPorEntregar);

        // 2. Registrar autorización externa por el servicio de aplicación
        var respAutorizacion = await servicios.AutorizacionesExternas.Registrar(
            new RegistrarAutorizacionExternaComando(
                Guid.CreateVersion7(),
                "ACTA-DIR-EXT-2026-042",
                new DateOnly(2026, 12, 14),
                "Directorio Externo",
                Observacion: "Aprobación ordinaria de crédito de consumo"),
            ct);

        Assert.True(respAutorizacion.EsExito, respAutorizacion.EsFallo ? respAutorizacion.Error.Mensaje : null);
        var autorizacionId = respAutorizacion.Valor.AutorizacionId;

        // 3. Adversarial: intentar aprobar en INGRESADA (sin análisis de capacidad de pago) debe rechazarse
        var rechazoSinAnalisis = await servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
            new ResolverSolicitudConAutorizacionExternaComando(
                Guid.CreateVersion7(),
                dtoSolicitud.SolicitudId,
                autorizacionId,
                Aprobada: true,
                "Intento sin análisis"),
            ct);

        Assert.False(rechazoSinAnalisis.Exito);
        Assert.Equal("E-CRE-ANALISIS-NO-ENCONTRADO", rechazoSinAnalisis.Error?.Codigo);

        // 4. Completar expediente adjuntando el documento obligatorio
        var respAdjuntar = await servicios.CompletarExpediente.AdjuntarDocumentoParaServicio(
            new AdjuntarDocumentoComando(
                Guid.CreateVersion7(),
                dtoSolicitud.SolicitudId,
                requisitoObligatorio.RequisitoDocumentalId,
                "SOLICITUD",
                new ArchivoDocumentoEntrada(
                    "solicitud-firmada.pdf",
                    "CONFIDENCIAL",
                    Encoding.UTF8.GetBytes("%PDF-1.7 solicitud firmada socio piloto"),
                    IdPoliticaRetencionSemilla)),
            ct);

        Assert.True(respAdjuntar.Exito, respAdjuntar.Error?.Mensaje);
        Assert.Equal("COMPLETO", respAdjuntar.Datos!.EstadoExpediente);

        // 5. Ejecutar análisis de capacidad de pago (pasa INGRESADA -> EN_ANALISIS con sobreendeudamiento)
        var respAnalisis = await servicios.AnalizarCapacidad.AnalizarParaServicio(
            new AnalizarCapacidadPagoComando(
                Guid.CreateVersion7(),
                dtoSolicitud.SolicitudId,
                IngresosCentavos: 100_000L,
                GastosCentavos: 30_000L,
                DeudasMensualesCentavos: 45_000L,
                PuntajeCaracter: 85,
                PuntajeCapacidad: 70,
                PuntajeCapital: 80,
                PuntajeColateral: 75,
                PuntajeCondiciones: 80),
            ct);

        Assert.True(respAnalisis.Exito, respAnalisis.Error?.Mensaje);
        Assert.Equal("EN_ANALISIS", respAnalisis.Datos!.EstadoSolicitud);
        Assert.True(respAnalisis.Datos.Sobreendeudado);

        // 6. Adversarial: socio sobreendeudado sin justificación o con texto trivial ("OK") -> RECHAZADO
        var rechazoSinExcepcion = await servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
            new ResolverSolicitudConAutorizacionExternaComando(
                Guid.CreateVersion7(),
                dtoSolicitud.SolicitudId,
                autorizacionId,
                Aprobada: true,
                Observacion: "OK"),
            ct);

        Assert.False(rechazoSinExcepcion.Exito);
        Assert.Equal("E-CRE-EXCEPCION-REQUERIDA", rechazoSinExcepcion.Error?.Codigo);

        // 7. Aprobar externamente con justificación explícita -> conserva observación en DTO y auditoría
        var comandoAprobacionId = Guid.CreateVersion7();
        const string observacionExcepcion = "Excepción aprobada por ingresos estacionales comprobados en acta.";
        var respAprobacion = await servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
            new ResolverSolicitudConAutorizacionExternaComando(
                comandoAprobacionId,
                dtoSolicitud.SolicitudId,
                autorizacionId,
                Aprobada: true,
                observacionExcepcion),
            ct);

        Assert.True(respAprobacion.Exito, respAprobacion.Error?.Mensaje);
        Assert.Equal("APROBADA", respAprobacion.Datos!.EstadoSolicitud);
        Assert.Equal(observacionExcepcion, respAprobacion.Datos.Observacion);

        // 8. Adversarial de idempotencia: mismo ComandoId cambiando decisión (true -> false) -> CONFLICTO
        var conflictoDecision = await servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
            new ResolverSolicitudConAutorizacionExternaComando(
                comandoAprobacionId,
                dtoSolicitud.SolicitudId,
                autorizacionId,
                Aprobada: false,
                observacionExcepcion),
            ct);

        Assert.False(conflictoDecision.Exito);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoDecision.Error?.Codigo);

        // 9. Adversarial de idempotencia: mismo ComandoId cambiando autorización -> CONFLICTO
        var conflictoAutorizacion = await servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
            new ResolverSolicitudConAutorizacionExternaComando(
                comandoAprobacionId,
                dtoSolicitud.SolicitudId,
                Guid.CreateVersion7(),
                Aprobada: true,
                observacionExcepcion),
            ct);

        Assert.False(conflictoAutorizacion.Exito);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoAutorizacion.Error?.Codigo);

        // 10. Adversarial: doble aprobación con nuevo ComandoId -> RECHAZADA por máquina de estados
        var rechazoDobleAprobacion = await servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
            new ResolverSolicitudConAutorizacionExternaComando(
                Guid.CreateVersion7(),
                dtoSolicitud.SolicitudId,
                autorizacionId,
                Aprobada: true,
                observacionExcepcion),
            ct);

        Assert.False(rechazoDobleAprobacion.Exito);
        Assert.Equal("E-CRE-SOLICITUD-ESTADO", rechazoDobleAprobacion.Error?.Codigo);

        // 11. Conceder crédito con rol personalizado RESPONSABLE_FINANCIERO y tasa del producto (15% TNA)
        var respConcesion = await servicios.ConcederCredito.ConcederParaServicio(
            new ConcederCreditoComando(
                Guid.CreateVersion7(),
                dtoSolicitud.SolicitudId,
                "FRANCES",
                "PAG-V16-0001",
                "Caja Fuerte 1",
                "170150"),
            ct);

        Assert.True(respConcesion.Exito, respConcesion.Error?.Mensaje);
        var dtoCredito = Assert.IsType<CreditoConcedidoDto>(respConcesion.Datos);
        Assert.Equal(250_000L, dtoCredito.MontoCentavos);
        Assert.Equal(12, dtoCredito.NumeroCuotas);
        Assert.Equal(150_000L, dtoCredito.TasaNominalAnualMillonesimas);
        Assert.Equal("CONCEDIDO", dtoCredito.Estado);
        Assert.Equal(12, dtoCredito.TablaAmortizacion.Count);

        // 12. Adversarial: doble concesión con nuevo ComandoId no duplica cartera
        var rechazoDobleConcesion = await servicios.ConcederCredito.ConcederParaServicio(
            new ConcederCreditoComando(
                Guid.CreateVersion7(),
                dtoSolicitud.SolicitudId,
                "FRANCES",
                "PAG-V16-0002",
                "Caja Fuerte 1",
                "170150"),
            ct);

        Assert.False(rechazoDobleConcesion.Exito);

        // 13. Verificar auditoría funcional con observación conservada, 0 filas en gobierno/manual y 1 crédito
        using var cn = AbrirConexion();
        Assert.Equal(0, await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pla_version_manual;"));
        Assert.Equal(0, await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM gob_resolucion_organo;"));
        Assert.Equal(1, await cn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM cre_credito WHERE solicitud_id = @id;",
            new { id = dtoSolicitud.SolicitudId.ToString("D") }));

        var eventoAuditoria = await cn.QuerySingleAsync<(string? Motivo, string? DetalleResumen)>(
            """
            SELECT motivo AS Motivo, detalle_resumen AS DetalleResumen
            FROM aud_evento_operacion
            WHERE entidad = 'cre_solicitud_credito'
              AND recurso_id = @id
              AND operacion = 'creditos.resolver_con_autorizacion_externa';
            """,
            new { id = dtoSolicitud.SolicitudId.ToString("D") });

        Assert.Equal(observacionExcepcion, eventoAuditoria.Motivo);
        Assert.Contains(observacionExcepcion, eventoAuditoria.DetalleResumen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NegarSolicitudConAutorizacionExterna_ConservaObservacionYRevocarPermisoConSesionAbiertaRechaza()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = await PrepararEscenarioSinGobiernoNiManualAsync(registrarPoliticaCredito: true, ct);
        var servicios = CrearServiciosCredito();

        using var ambito = SesionActual.Establecer(
            escenario.UsuarioId,
            "responsable.negativa",
            escenario.SesionId,
            ["RESPONSABLE_FINANCIERO"]);

        var sol = await servicios.RecibirSolicitud.PresentarSolicitudParaServicio(
            new PresentarSolicitudComando(
                Guid.CreateVersion7(), escenario.SocioId, escenario.ProductoId,
                200_000L, 12, "Capital de trabajo", 45_000L, "Archivador V16"),
            ct);
        Assert.True(sol.Exito, sol.Error?.Mensaje);
        var dtoSol = sol.Datos!;

        var aut = await servicios.AutorizacionesExternas.Registrar(
            new RegistrarAutorizacionExternaComando(
                Guid.CreateVersion7(), "ACTA-NEG-2026-01", new DateOnly(2026, 12, 14), "Directorio Externo"),
            ct);
        Assert.True(aut.EsExito);

        var doc = await servicios.CompletarExpediente.AdjuntarDocumentoParaServicio(
            new AdjuntarDocumentoComando(
                Guid.CreateVersion7(), dtoSol.SolicitudId, dtoSol.DocumentosPorEntregar[0].RequisitoDocumentalId,
                "SOLICITUD", new ArchivoDocumentoEntrada("sol.pdf", "CONFIDENCIAL", Encoding.UTF8.GetBytes("%PDF-1.7"), IdPoliticaRetencionSemilla)),
            ct);
        Assert.True(doc.Exito, doc.Error?.Mensaje);

        var analisis = await servicios.AnalizarCapacidad.AnalizarParaServicio(
            new AnalizarCapacidadPagoComando(
                Guid.CreateVersion7(), dtoSol.SolicitudId, 120_000L, 40_000L, 10_000L, 80, 80, 80, 80, 80),
            ct);
        Assert.True(analisis.Exito, analisis.Error?.Mensaje);

        // 1. Revocar la vigencia del rol del usuario (un día antes de la fecha operativa) con la sesión abierta
        using (var cn = AbrirConexion())
        {
            await cn.ExecuteAsync(
                """
                UPDATE aud_usuario_rol
                SET hasta = date((SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1), '-1 day')
                WHERE usuario_id = @uid;
                """,
                new { uid = escenario.UsuarioId.ToString("D") });
        }

        var rechazoPermisoRevocado = await servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
            new ResolverSolicitudConAutorizacionExternaComando(
                Guid.CreateVersion7(), dtoSol.SolicitudId, aut.Valor.AutorizacionId,
                Aprobada: false, "Crédito negado por insuficiencia de capacidad de pago."),
            ct);
        Assert.False(rechazoPermisoRevocado.Exito);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoPermisoRevocado.Error?.Codigo);

        // 2. Restaurar vigencia del rol y registrar negativa con observación -> debe conservar la observación
        using (var cn = AbrirConexion())
        {
            await cn.ExecuteAsync(
                """
                UPDATE aud_usuario_rol
                SET hasta = NULL
                WHERE usuario_id = @uid;
                """,
                new { uid = escenario.UsuarioId.ToString("D") });
        }

        const string motivoNegativa = "Crédito negado por insuficiencia de capacidad de pago.";
        var respNegativa = await servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
            new ResolverSolicitudConAutorizacionExternaComando(
                Guid.CreateVersion7(), dtoSol.SolicitudId, aut.Valor.AutorizacionId,
                Aprobada: false, motivoNegativa),
            ct);

        Assert.True(respNegativa.Exito, respNegativa.Error?.Mensaje);
        Assert.Equal("NEGADA", respNegativa.Datos!.EstadoSolicitud);
        Assert.Equal(motivoNegativa, respNegativa.Datos.Observacion);

        using (var cn = AbrirConexion())
        {
            var evento = await cn.QuerySingleAsync<(string? Motivo, string? DetalleResumen)>(
                """
                SELECT motivo AS Motivo, detalle_resumen AS DetalleResumen
                FROM aud_evento_operacion
                WHERE entidad = 'cre_solicitud_credito' AND recurso_id = @id
                  AND operacion = 'creditos.resolver_con_autorizacion_externa';
                """,
                new { id = dtoSol.SolicitudId.ToString("D") });
            Assert.Equal(motivoNegativa, evento.Motivo);
            Assert.Contains(motivoNegativa, evento.DetalleResumen, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ResolverConcurrentementeConDosDecisionesDistintas_SoloPermiteUnaTransicionValida()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = await PrepararEscenarioSinGobiernoNiManualAsync(registrarPoliticaCredito: true, ct);
        var servicios = CrearServiciosCredito();

        using var ambito = SesionActual.Establecer(
            escenario.UsuarioId,
            "responsable.concurrente",
            escenario.SesionId,
            ["RESPONSABLE_FINANCIERO"]);

        var sol = await servicios.RecibirSolicitud.PresentarSolicitudParaServicio(
            new PresentarSolicitudComando(
                Guid.CreateVersion7(), escenario.SocioId, escenario.ProductoId,
                200_000L, 12, "Capital de trabajo", 45_000L, "Archivador V16"),
            ct);
        Assert.True(sol.Exito, sol.Error?.Mensaje);
        var dtoSol = sol.Datos!;

        var aut = await servicios.AutorizacionesExternas.Registrar(
            new RegistrarAutorizacionExternaComando(
                Guid.CreateVersion7(), "ACTA-CONC-2026-01", new DateOnly(2026, 12, 14), "Directorio Externo"),
            ct);
        Assert.True(aut.EsExito);

        var doc = await servicios.CompletarExpediente.AdjuntarDocumentoParaServicio(
            new AdjuntarDocumentoComando(
                Guid.CreateVersion7(), dtoSol.SolicitudId, dtoSol.DocumentosPorEntregar[0].RequisitoDocumentalId,
                "SOLICITUD", new ArchivoDocumentoEntrada("sol.pdf", "CONFIDENCIAL", Encoding.UTF8.GetBytes("%PDF-1.7"), IdPoliticaRetencionSemilla)),
            ct);
        Assert.True(doc.Exito, doc.Error?.Mensaje);

        var analisis = await servicios.AnalizarCapacidad.AnalizarParaServicio(
            new AnalizarCapacidadPagoComando(
                Guid.CreateVersion7(), dtoSol.SolicitudId, 150_000L, 40_000L, 5_000L, 85, 85, 85, 85, 85),
            ct);
        Assert.True(analisis.Exito, analisis.Error?.Mensaje);

        var tareaAprobar = Task.Run(() =>
        {
            using var s = SesionActual.Establecer(escenario.UsuarioId, "responsable.concurrente", escenario.SesionId, ["RESPONSABLE_FINANCIERO"]);
            return servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
                new ResolverSolicitudConAutorizacionExternaComando(
                    Guid.CreateVersion7(), dtoSol.SolicitudId, aut.Valor.AutorizacionId, Aprobada: true, "Aprobación concurrente"),
                ct);
        }, ct);

        var tareaNegar = Task.Run(() =>
        {
            using var s = SesionActual.Establecer(escenario.UsuarioId, "responsable.concurrente", escenario.SesionId, ["RESPONSABLE_FINANCIERO"]);
            return servicios.ResolverSolicitud.ResolverConAutorizacionExternaParaServicio(
                new ResolverSolicitudConAutorizacionExternaComando(
                    Guid.CreateVersion7(), dtoSol.SolicitudId, aut.Valor.AutorizacionId, Aprobada: false, "Negación concurrente"),
                ct);
        }, ct);

        var resultados = await Task.WhenAll(tareaAprobar, tareaNegar);

        // Exactamente UNA debe triunfar y la otra debe fallar por máquina de estados
        Assert.Equal(1, resultados.Count(r => r.Exito));
        Assert.Equal(1, resultados.Count(r => !r.Exito));
        var fallida = resultados.Single(r => !r.Exito);
        Assert.Equal("E-CRE-SOLICITUD-ESTADO", fallida.Error?.Codigo);

        using var cn = AbrirConexion();
        var estadoFinal = await cn.QuerySingleAsync<string>(
            "SELECT estado FROM cre_solicitud_credito WHERE solicitud_id = @id;",
            new { id = dtoSol.SolicitudId.ToString("D") });
        Assert.Equal(resultados.Single(r => r.Exito).Datos!.EstadoSolicitud, estadoFinal);
    }

    [Fact]
    public async Task ResolverSolicitudConAutorizacionExternaGrpc_SinDecisionExplicita_RechazaSinModificarEstado()
    {
        var servicios = CrearServiciosCredito();
        var grpc = new CreditoGrpc(
            servicios.CompletarExpediente,
            servicios.RecibirSolicitud,
            servicios.AnalizarCapacidad,
            servicios.ResolverSolicitud,
            servicios.ConcederCredito);

        // Construir solicitud gRPC omitiendo explícitamente el campo opcional `aprobada`
        var tipoSolicitud = typeof(CreditoGrpc).Assembly
            .GetReferencedAssemblies()
            .Select(System.Reflection.Assembly.Load)
            .Select(a => a.GetType("SICAFIN.Contratos.Credito.ResolverSolicitudAutorizacionExternaSolicitud"))
            .First(t => t is not null)!;
        var tipoComandoId = typeof(CreditoGrpc).Assembly
            .GetReferencedAssemblies()
            .Select(System.Reflection.Assembly.Load)
            .Select(a => a.GetType("SICAFIN.Contratos.Comun.ComandoId"))
            .First(t => t is not null)!;

        var comandoIdProto = Activator.CreateInstance(tipoComandoId)!;
        tipoComandoId.GetProperty("Valor")!.SetValue(comandoIdProto, Guid.CreateVersion7().ToString("D"));

        var solicitudProto = Activator.CreateInstance(tipoSolicitud)!;
        tipoSolicitud.GetProperty("ComandoId")!.SetValue(solicitudProto, comandoIdProto);
        tipoSolicitud.GetProperty("SolicitudId")!.SetValue(solicitudProto, Guid.CreateVersion7().ToString("D"));
        tipoSolicitud.GetProperty("AutorizacionExternaId")!.SetValue(solicitudProto, Guid.CreateVersion7().ToString("D"));
        // NO seteamos Aprobada -> HasAprobada == false

        var metodo = typeof(CreditoGrpc).GetMethod(nameof(CreditoGrpc.ResolverSolicitudConAutorizacionExterna))!;
        var tarea = (Task)metodo.Invoke(grpc, [solicitudProto, new ContextoGrpcPrueba()])!;
        await tarea;
        var respuesta = tarea.GetType().GetProperty("Result")!.GetValue(tarea)!;

        var exito = (bool)respuesta.GetType().GetProperty("Exito")!.GetValue(respuesta)!;
        var error = respuesta.GetType().GetProperty("Error")!.GetValue(respuesta)!;
        var codigo = (string)error.GetType().GetProperty("Codigo")!.GetValue(error)!;

        Assert.False(exito);
        Assert.Equal("E-CRE-DECISION-REQUERIDA", codigo);
    }

    [Fact]
    public async Task PresentarSolicitudCredito_SinPoliticaNiManual_RechazaConErrorManualNoVigente()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = await PrepararEscenarioSinGobiernoNiManualAsync(registrarPoliticaCredito: false, ct);
        var servicios = CrearServiciosCredito();

        using var ambito = SesionActual.Establecer(
            escenario.UsuarioId,
            "operador.credito.sinpolitica",
            escenario.SesionId,
            ["RESPONSABLE_FINANCIERO"]);

        var resp = await servicios.RecibirSolicitud.PresentarSolicitudParaServicio(
            new PresentarSolicitudComando(
                Guid.CreateVersion7(),
                escenario.SocioId,
                escenario.ProductoId,
                250_000L,
                12,
                "Capital de trabajo",
                45_000L,
                "Archivador V16"),
            ct);

        Assert.False(resp.Exito);
        Assert.Equal("E-CRE-MANUAL-NO-VIGENTE", resp.Error?.Codigo);
    }

    [Fact]
    public async Task SolicitudCredito_ConManualYPoliticaSimultaneos_RechazaAmbiguedadEnDominioYBaseDeDatos()
    {
        var ct = TestContext.Current.CancellationToken;

        var resDominio = SolicitudCredito.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            versionManualId: Guid.CreateVersion7(),
            Dinero.DeCentavos(100_000),
            12,
            "Capital de trabajo",
            Dinero.DeCentavos(20_000),
            Tasa.DeMillonesimas(50_000),
            socioEsDignatario: false,
            versionPoliticaId: Guid.CreateVersion7());

        Assert.True(resDominio.EsFallo);
        Assert.Equal("E-CRE-MANUAL-ID", resDominio.Error.Codigo);

        var escenario = await PrepararEscenarioSinGobiernoNiManualAsync(registrarPoliticaCredito: true, ct);
        using var cn = AbrirConexion();
        var ex = await Assert.ThrowsAsync<SqliteException>(() => cn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, version_politica_id,
                monto, plazo_meses, destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, estado
            ) VALUES (
                @solicitudId, @socioId, @productoId, @manualId, @politicaId,
                100000, 12, 'Prueba XOR', 20000, 10000, 0, 'INGRESADA'
            );
            """,
            new
            {
                solicitudId = Guid.CreateVersion7().ToString("D"),
                socioId = escenario.SocioId.ToString("D"),
                productoId = escenario.ProductoId.ToString("D"),
                manualId = Guid.CreateVersion7().ToString("D"),
                politicaId = escenario.VersionPoliticaId!.Value.ToString("D"),
            },
            cancellationToken: ct)));

        Assert.Equal(19, ex.SqliteErrorCode);
    }

    [Fact]
    public async Task MigracionV15ConSolicitudAmbigua_DetieneMigracionAtómicamenteSinDescartarReferenciasHistoricas()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaV15Ambigua = Path.Combine(CarpetaTemporal, "caja-v15-ambigua.db");
        const string clavePrueba = "ClaveLaboratorioAmbiguaV16#2026!";

        var esquemaV16 = LeerRecursoEmbebido("SICAFIN.Esquema.schema.sql");
        var semilla = LeerRecursoEmbebido("SICAFIN.Esquema.semilla.sql");
        var esquemaV15Anterior = ConstruirEsquemaV15Anterior(esquemaV16);
        FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(rutaV15Ambigua, clavePrueba, esquemaV15Anterior, semilla, versionEsquema: 15);

        var fabrica = CrearFabricaCifrada(rutaV15Ambigua, clavePrueba);
        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);

        var historica = await SembrarSolicitudHistoricaAsync(fabrica, incluirTambienPolitica: true);

        var carpetaRespaldos = Path.Combine(CarpetaTemporal, "respaldos-ambigua");
        Directory.CreateDirectory(carpetaRespaldos);
        var resultado = await ActualizadorBase.MigrarConRespaldoPrevioParaServicio(
            fabrica,
            FabricaConexiones.VersionEsquemaActual,
            carpetaRespaldos,
            new RelojPrueba(Instante),
            ct);

        // La migración DEBE detenerse sin borrar silenciosamente version_manual_id
        Assert.False(resultado.Exito);

        using var cn = fabrica.AbrirAdministracionTecnica();
        Assert.Equal(15, await cn.ExecuteScalarAsync<int>("PRAGMA user_version;"));
        var fila = await cn.QuerySingleAsync<(string? ManualId, string? PoliticaId)>(
            """
            SELECT version_manual_id AS ManualId, version_politica_id AS PoliticaId
            FROM cre_solicitud_credito
            WHERE solicitud_id = @id;
            """,
            new { id = historica.SolicitudId });

        Assert.Equal(historica.VersionManualId, fila.ManualId);
        Assert.Equal(historica.VersionPoliticaId, fila.PoliticaId);
    }

    [Fact]
    public async Task MigracionCifradaDesdeV14YDesdeV15AnteriorAV16_PreservaHistoricoYConvergeAInstalacionNueva()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaNueva = Path.Combine(CarpetaTemporal, "caja-v16-nueva.db");
        var rutaV14 = Path.Combine(CarpetaTemporal, "caja-v14-a-v16.db");
        var rutaV15Anterior = Path.Combine(CarpetaTemporal, "caja-v15-ant-a-v16.db");
        const string clavePrueba = "ClaveLaboratorioMigracionV16#2026!";

        var esquemaV16 = LeerRecursoEmbebido("SICAFIN.Esquema.schema.sql");
        var semilla = LeerRecursoEmbebido("SICAFIN.Esquema.semilla.sql");

        FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(rutaNueva, clavePrueba, esquemaV16, semilla, versionEsquema: FabricaConexiones.VersionEsquemaActual);
        FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(rutaV14, clavePrueba, ConstruirEsquemaV14DesdeActual(esquemaV16), semilla, versionEsquema: 14);
        FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(rutaV15Anterior, clavePrueba, ConstruirEsquemaV15Anterior(esquemaV16), semilla, versionEsquema: 15);

        var fabricaNueva = CrearFabricaCifrada(rutaNueva, clavePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabricaNueva.VerificarArranque().Estado);

        foreach (var (rutaOrigen, etiqueta) in new[] { (rutaV14, "v14"), (rutaV15Anterior, "v15-anterior") })
        {
            var fabricaOrigen = CrearFabricaCifrada(rutaOrigen, clavePrueba);
            Assert.Equal(EstadoArranque.Restringido, fabricaOrigen.VerificarArranque().Estado);

            var historica = await SembrarSolicitudHistoricaAsync(fabricaOrigen, incluirTambienPolitica: false);

            var carpetaRespaldos = Path.Combine(CarpetaTemporal, $"respaldos-{etiqueta}");
            Directory.CreateDirectory(carpetaRespaldos);
            var resultado = await ActualizadorBase.MigrarConRespaldoPrevioParaServicio(
                fabricaOrigen,
                FabricaConexiones.VersionEsquemaActual,
                carpetaRespaldos,
                new RelojPrueba(Instante),
                ct);

            Assert.True(resultado.Exito, $"{etiqueta}: {resultado.MensajeError}");
            Assert.True(resultado.AplicoCambios);
            Assert.Equal(EstadoArranque.Operativo, fabricaOrigen.VerificarArranque().Estado);

            using var cnMigrada = fabricaOrigen.Abrir();
            Assert.Equal(FabricaConexiones.VersionEsquemaActual, await cnMigrada.ExecuteScalarAsync<int>("PRAGMA user_version;"));
            Assert.Equal("ok", await cnMigrada.ExecuteScalarAsync<string>("PRAGMA integrity_check;"));
            Assert.Empty(await cnMigrada.QueryAsync("PRAGMA foreign_key_check;"));

            var filaMigrada = await cnMigrada.QuerySingleAsync<FilaSolicitudCompleta>(
                """
                SELECT solicitud_id AS SolicitudId, socio_id AS SocioId, producto_id AS ProductoId,
                       version_manual_id AS VersionManualId, version_politica_id AS VersionPoliticaId,
                       monto AS Monto, plazo_meses AS PlazoMeses, destino AS Destino,
                       capacidad_pago AS CapacidadPago, pct_sobre_activos AS PctSobreActivos,
                       socio_es_dignatario AS SocioEsDignatario, resolucion_id AS ResolucionId,
                       autorizacion_id AS AutorizacionId, estado AS Estado
                FROM cre_solicitud_credito
                WHERE solicitud_id = @id;
                """,
                new { id = historica.SolicitudId });

            Assert.Equal(historica.SolicitudId, filaMigrada.SolicitudId);
            Assert.Equal(historica.SocioId, filaMigrada.SocioId);
            Assert.Equal(historica.ProductoId, filaMigrada.ProductoId);
            Assert.Equal(historica.VersionManualId, filaMigrada.VersionManualId);
            Assert.Null(filaMigrada.VersionPoliticaId);
            Assert.Equal(475_000L, filaMigrada.Monto);
            Assert.Equal(18L, filaMigrada.PlazoMeses);
            Assert.Equal("Ampliación de taller artesanal", filaMigrada.Destino);
            Assert.Equal(52_500L, filaMigrada.CapacidadPago);
            Assert.Equal(47_500L, filaMigrada.PctSobreActivos);
            Assert.Equal(1L, filaMigrada.SocioEsDignatario);
            Assert.Equal(historica.ResolucionId, filaMigrada.ResolucionId);
            Assert.Null(filaMigrada.AutorizacionId);
            Assert.Equal("APROBADA", filaMigrada.Estado);

            using var cnNueva = fabricaNueva.Abrir();
            var colsNueva = (await cnNueva.QueryAsync<string>("SELECT name FROM pragma_table_info('cre_solicitud_credito') ORDER BY cid;")).ToArray();
            var colsMigrada = (await cnMigrada.QueryAsync<string>("SELECT name FROM pragma_table_info('cre_solicitud_credito') ORDER BY cid;")).ToArray();
            Assert.Equal(colsNueva, colsMigrada);

            var indicesNueva = (await cnNueva.QueryAsync<string>("SELECT name FROM sqlite_master WHERE type='index' AND tbl_name='cre_solicitud_credito' AND sql IS NOT NULL ORDER BY name;")).ToArray();
            var indicesMigrada = (await cnMigrada.QueryAsync<string>("SELECT name FROM sqlite_master WHERE type='index' AND tbl_name='cre_solicitud_credito' AND sql IS NOT NULL ORDER BY name;")).ToArray();
            Assert.Equal(indicesNueva, indicesMigrada);

            var triggersNueva = (await cnNueva.QueryAsync<(string Name, string Sql)>(
                "SELECT name AS Name, sql AS Sql FROM sqlite_master WHERE type='trigger' AND tbl_name='cre_solicitud_credito' ORDER BY name;")).ToList();
            var triggersMigrada = (await cnMigrada.QueryAsync<(string Name, string Sql)>(
                "SELECT name AS Name, sql AS Sql FROM sqlite_master WHERE type='trigger' AND tbl_name='cre_solicitud_credito' ORDER BY name;")).ToList();

            Assert.Equal(triggersNueva.Count, triggersMigrada.Count);
            for (var i = 0; i < triggersNueva.Count; i++)
            {
                Assert.Equal(triggersNueva[i].Name, triggersMigrada[i].Name);
                Assert.Equal(NormalizarSql(triggersNueva[i].Sql), NormalizarSql(triggersMigrada[i].Sql));
            }
        }
    }

    private ServiciosCreditoPrueba CrearServiciosCredito()
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consulta = new ConsultaSql(fabrica);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var docRepo = new DocumentoCreditoRepositorio();
        var expRepo = new ExpedienteCreditoRepositorio(docRepo);
        var solRepo = new SolicitudCreditoRepositorio();
        var prodRepo = new ProductoCreditoRepositorio();
        var paramsRepo = new ParametrosVigentes(consulta);
        var usuRepo = new UsuarioRepositorio(consulta);
        var sesRepo = new SesionUsuarioRepositorio(consulta);
        var sesion = new SesionActual();
        var autRepo = new ReferenciaAutorizacionRepositorio(consulta);
        var histRepo = new EventoOperacionRepositorio(consulta);
        var analisisRepo = new AnalisisCreditoRepositorio();

        var recibir = new ServicioRecibirSolicitudDeCredito(
            ejecutor, solRepo, expRepo, prodRepo, paramsRepo, usuRepo, sesRepo, sesion);

        var completar = new ServicioCompletarExpedienteDeCredito(
            ejecutor, uow, traductor, solRepo, expRepo, docRepo,
            new ArchivoDigitalRepositorio(),
            new AlmacenArchivoDigitalLocal(Path.Combine(CarpetaTemporal, "archivos")),
            usuRepo, sesRepo, sesion, reloj);

        var analizar = new ServicioAnalizarCapacidadDePago(
            ejecutor, solRepo, expRepo, analisisRepo, prodRepo, paramsRepo, usuRepo, sesRepo, sesion);

        var autorizaciones = new ServicioAutorizacionesExternas(
            ejecutor, autRepo, histRepo, sesion, reloj);

        var resolver = new ServicioResolverSolicitudEnComite(
            ejecutor, uow, solRepo, expRepo, analisisRepo, prodRepo,
            new ManualCreditoRepositorio(), new SesionRepositorio(), new ResolucionComiteRepositorio(),
            paramsRepo, usuRepo, sesRepo, sesion, reloj, autRepo, histRepo);

        var conceder = new ServicioConcederCredito(
            ejecutor, solRepo, new CreditoRepositorio(), prodRepo,
            new SegmentoCreditoRepositorio(consulta), new ManualCreditoRepositorio(),
            paramsRepo, usuRepo, sesRepo, sesion);

        return new ServiciosCreditoPrueba(recibir, completar, analizar, autorizaciones, resolver, conceder);
    }

    private async Task<EscenarioSinGobierno> PrepararEscenarioSinGobiernoNiManualAsync(
        bool registrarPoliticaCredito,
        CancellationToken ct)
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        await cn.ExecuteAsync(
            """
            UPDATE cfg_capacidad_institucion
            SET estado = 'DESHABILITADA'
            WHERE capacidad_id IN (
                SELECT capacidad_id FROM cfg_capacidad WHERE codigo IN ('GOBIERNO', 'GESTION_NORMATIVA')
            );
            """,
            transaction: tx);

        var fechaOperativaExistente = await cn.ExecuteScalarAsync<string?>(
            "SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado = 'ABIERTA' LIMIT 1;",
            transaction: tx);
        if (string.IsNullOrWhiteSpace(fechaOperativaExistente))
        {
            await cn.ExecuteAsync(
                """
                INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
                VALUES (@fechaId, '2026-12-14', 'ABIERTA', @ahora, @sistema);
                """,
                new
                {
                    fechaId = Guid.CreateVersion7().ToString("D"),
                    ahora = Instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);
        }

        await cn.ExecuteAsync(
            """
            INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
            INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
            INSERT OR IGNORE INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170150', '1701', 'Quito', 'URBANA');
            """,
            transaction: tx);

        var rolPersonalizadoId = Guid.CreateVersion7();
        var personaUsuarioId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();

        await cn.ExecuteAsync(
            """
            INSERT INTO aud_rol (rol_id, nombre)
            VALUES (@rolId, 'RESPONSABLE_FINANCIERO');
            INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES
                (@rolId, 'd5.recibir_solicitud_de_credito', 0),
                (@rolId, 'd5.completar_expediente_de_credito', 0),
                (@rolId, 'd5.analizar_capacidad_de_pago', 0),
                (@rolId, 'd5.resolver_solicitud_en_comite', 0),
                (@rolId, 'd5.conceder_credito', 0);
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Responsable', 'Financiero', NULL,
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-14T14:55:00.000Z', '127.0.0.1', 'Caja-Personalizada', 'EXITO', @huella);
            """,
            new
            {
                rolId = rolPersonalizadoId.ToString("D"),
                personaId = personaUsuarioId.ToString("D"),
                identificacion = $"17{Random.Shared.Next(10000000, 99999999)}",
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario = $"resp.fin.{Random.Shared.Next(1000, 9999)}",
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            tx);

        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        await cn.ExecuteAsync(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Socio', 'Piloto', NULL,
                '1988-03-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 150000, 0, '2025-01-01T08:00:00.000Z'
            );
            INSERT INTO per_socio (
                socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador
            ) VALUES (
                @socioId, @personaId, @numSocio, '2025-01-10', 'ACTIVO', 0
            );
            """,
            new
            {
                personaId = personaSocioId.ToString("D"),
                identificacion = $"11{Random.Shared.Next(10000000, 99999999)}",
                socioId = socioId.ToString("D"),
                numSocio = $"SOC-V16-{Random.Shared.Next(1000, 9999)}",
            },
            tx);

        var productoId = Guid.CreateVersion7();
        var evalRiesgoId = Guid.CreateVersion7();
        var requisitoId = Guid.CreateVersion7();
        var perfilId = Guid.CreateVersion7();
        await cn.ExecuteAsync(
            """
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde
            ) VALUES (
                @productoId, 'CREDITO', 'CRE-V16', 'Crédito Micro Sin Gobierno', 'EN_EVALUACION', 10000, NULL, '2026-01-01'
            );
            INSERT INTO pla_evaluacion_riesgo_producto (
                evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha
            ) VALUES (
                @evalRiesgoId, @productoId, 'Riesgo de crédito ordinario', 'BAJO', 'Verificación de capacidad de pago', NULL, '2026-01-01'
            );
            UPDATE cmp_producto_financiero
            SET evaluacion_riesgo_id = @evalRiesgoId,
                estado = 'ACTIVO'
            WHERE producto_id = @productoId;
            INSERT INTO cre_producto_credito (
                producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo,
                plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id
            ) VALUES (
                @productoId, @segmentoId, 'Crédito Micro Sin Gobierno', 'FRANCES', 150000, 1000000,
                36, 0, 0, NULL
            );
            INSERT INTO cre_perfil_sujeto_credito (
                perfil_sujeto_id, producto_id, edad_min, edad_max, actividades, genero, ingreso_minimo
            ) VALUES (
                @perfilId, @productoId, 18, 70, 'COMERCIO,SERVICIOS', 'TODOS', 50000
            );
            INSERT INTO cre_requisito_documental (
                requisito_documental_id, producto_id, documento, obligatorio, aplica_garante
            ) VALUES (
                @requisitoId, @productoId, 'Solicitud firmada', 1, 0
            );
            """,
            new
            {
                productoId = productoId.ToString("D"),
                evalRiesgoId = evalRiesgoId.ToString("D"),
                segmentoId = IdSegmentoConsumo.ToString("D"),
                perfilId = perfilId.ToString("D"),
                requisitoId = requisitoId.ToString("D"),
            },
            tx);

        await cn.ExecuteAsync(
            """
            INSERT INTO cfg_parametro_institucional (
                parametro_institucional_id, codigo, valor, unidad, vigente_desde, vigente_hasta,
                referencia_origen, registrado_por, registrado_en
            ) VALUES
                (@idPct, 'PCT_CRED_SOCIO', 100000, 'MILLONESIMAS', '2026-01-01', NULL, 'Política de Crédito 2026', @sistema, @ahora),
                (@idBase, 'BASE_DIAS_ANIO', 360, 'DIAS', '2026-01-01', NULL, 'Política de Crédito 2026', @sistema, @ahora),
                (@idRatio, 'RATIO_MAX_ENDEUDAMIENTO', 400000, 'TASA_MILLONESIMAS', '2026-01-01', NULL, 'Política de Crédito 2026', @sistema, @ahora);
            """,
            new
            {
                idPct = Guid.CreateVersion7().ToString("D"),
                idBase = Guid.CreateVersion7().ToString("D"),
                idRatio = Guid.CreateVersion7().ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                ahora = Instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            },
            tx);

        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        await cn.ExecuteAsync(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicioId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO');
            INSERT INTO con_saldo_contable (cuenta_contable_id, periodo_contable_id, saldo_inicial, debitos, creditos, saldo_final)
            VALUES (@cuentaActivoId, @periodoId, 10000000, 0, 0, 10000000);
            """,
            new
            {
                ejercicioId = ejercicioId.ToString("D"),
                periodoId = periodoId.ToString("D"),
                cuentaActivoId = IdCuentaActivo.ToString("D"),
            },
            tx);

        Guid? versionPoliticaId = null;
        if (registrarPoliticaCredito)
        {
            var politicaId = Guid.CreateVersion7();
            versionPoliticaId = Guid.CreateVersion7();
            await cn.ExecuteAsync(
                """
                INSERT INTO doc_politica_institucional (
                    politica_id, codigo, ambito, nombre, estado
                ) VALUES (
                    @politicaId, 'POL-CRE-2026', 'CREDITO', 'Política de Crédito Institucional', 'ACTIVA'
                );
                INSERT INTO doc_version_politica (
                    version_politica_id, politica_id, numero_version, vigente_desde, vigente_hasta,
                    resumen_cambios, registrado_por, registrado_en
                ) VALUES (
                    @versionPoliticaId, @politicaId, 1, '2026-01-01', NULL,
                    'Versión inicial de política de crédito', @sistema, @ahora
                );
                """,
                new
                {
                    politicaId = politicaId.ToString("D"),
                    versionPoliticaId = versionPoliticaId.Value.ToString("D"),
                    ahora = Instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);
        }

        tx.Commit();
        ct.ThrowIfCancellationRequested();
        return new EscenarioSinGobierno(usuarioId, sesionId, socioId, productoId, versionPoliticaId);
    }

    private static FabricaConexiones CrearFabricaCifrada(string ruta, string clave) =>
        new(
            new OpcionesConexion
            {
                RutaBase = ruta,
                ClaveBase = clave,
                Proteccion = ProteccionClave.Ninguna,
            },
            SesionActual.ObtenerSesionSql);

    private static string ConstruirEsquemaV15Anterior(string esquemaV16) =>
        ConstruirEsquemaV16DesdeActual(esquemaV16)
            .Replace(
                "CHECK ((version_manual_id IS NOT NULL AND version_politica_id IS NULL) OR (version_manual_id IS NULL AND version_politica_id IS NOT NULL))",
                "CHECK (version_manual_id IS NOT NULL OR version_politica_id IS NOT NULL)",
                StringComparison.Ordinal)
            .Replace("'version_politica_id', NEW.version_politica_id, ", string.Empty, StringComparison.Ordinal)
            .Replace("'version_politica_id', OLD.version_politica_id, ", string.Empty, StringComparison.Ordinal)
            .Replace("'autorizacion_id', NEW.autorizacion_id, ", string.Empty, StringComparison.Ordinal)
            .Replace("'autorizacion_id', OLD.autorizacion_id, ", string.Empty, StringComparison.Ordinal);

    private static string ConstruirEsquemaV14DesdeActual(string esquemaActual)
    {
        var esquemaV14 = ConstruirEsquemaV16DesdeActual(esquemaActual)
            .Replace(
                "    version_manual_id TEXT CHECK (version_manual_id IS NULL OR length(version_manual_id) = 36),\n    version_politica_id TEXT CHECK (version_politica_id IS NULL OR length(version_politica_id) = 36),\n",
                "    version_manual_id TEXT NOT NULL CHECK (length(version_manual_id) = 36),\n",
                StringComparison.Ordinal)
            .Replace(
                "    version_manual_id TEXT CHECK (version_manual_id IS NULL OR length(version_manual_id) = 36),\r\n    version_politica_id TEXT CHECK (version_politica_id IS NULL OR length(version_politica_id) = 36),\r\n",
                "    version_manual_id TEXT NOT NULL CHECK (length(version_manual_id) = 36),\r\n",
                StringComparison.Ordinal)
            .Replace(
                "    CHECK ((version_manual_id IS NOT NULL AND version_politica_id IS NULL) OR (version_manual_id IS NULL AND version_politica_id IS NOT NULL)),\n",
                string.Empty,
                StringComparison.Ordinal)
            .Replace(
                "    CHECK ((version_manual_id IS NOT NULL AND version_politica_id IS NULL) OR (version_manual_id IS NULL AND version_politica_id IS NOT NULL)),\r\n",
                string.Empty,
                StringComparison.Ordinal)
            .Replace(
                "    FOREIGN KEY (version_politica_id) REFERENCES doc_version_politica (version_politica_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n",
                string.Empty,
                StringComparison.Ordinal)
            .Replace(
                "    FOREIGN KEY (version_politica_id) REFERENCES doc_version_politica (version_politica_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\r\n",
                string.Empty,
                StringComparison.Ordinal)
            .Replace(
                "CREATE INDEX ix_cre_solicitud_credito__version_politica_id ON cre_solicitud_credito (version_politica_id);\n",
                string.Empty,
                StringComparison.Ordinal)
            .Replace(
                "CREATE INDEX ix_cre_solicitud_credito__version_politica_id ON cre_solicitud_credito (version_politica_id);\r\n",
                string.Empty,
                StringComparison.Ordinal)
            .Replace(", version_politica_id,", ",", StringComparison.Ordinal)
            .Replace("'version_politica_id', NEW.version_politica_id, ", string.Empty, StringComparison.Ordinal)
            .Replace("'version_politica_id', OLD.version_politica_id, ", string.Empty, StringComparison.Ordinal)
            .Replace("'autorizacion_id', NEW.autorizacion_id, ", string.Empty, StringComparison.Ordinal)
            .Replace("'autorizacion_id', OLD.autorizacion_id, ", string.Empty, StringComparison.Ordinal);

        var indiceTriggerPolitica = esquemaV14.IndexOf("CREATE TRIGGER trg_doc_politica_institucional__aud_insert", StringComparison.Ordinal);
        return indiceTriggerPolitica > 0 ? esquemaV14[..indiceTriggerPolitica] : esquemaV14;
    }

    private static string ConstruirEsquemaV16DesdeActual(string sql) =>
        sql.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("    solicitud_archivo_id TEXT CHECK (solicitud_archivo_id IS NULL OR length(solicitud_archivo_id) = 36),\n", string.Empty, StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (solicitud_archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n", string.Empty, StringComparison.Ordinal)
            .Replace("    resolucion_id TEXT CHECK (length(resolucion_id) = 36),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n    archivo_id TEXT CHECK (archivo_id IS NULL OR length(archivo_id) = 36),\n", "    resolucion_id TEXT CHECK (length(resolucion_id) = 36),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n", StringComparison.Ordinal)
            .Replace("    levantamiento_numero TEXT CHECK (length(trim(levantamiento_numero)) > 0 AND length(levantamiento_numero) <= 200),\n    archivo_id TEXT CHECK (archivo_id IS NULL OR length(archivo_id) = 36),\n", "    levantamiento_numero TEXT CHECK (length(trim(levantamiento_numero)) > 0 AND length(levantamiento_numero) <= 200),\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", "    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", "    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", StringComparison.Ordinal)
            .Replace("    revierte_asiento_id TEXT CHECK (length(revierte_asiento_id) = 36),\n", "    revierte_asiento_id TEXT UNIQUE CHECK (length(revierte_asiento_id) = 36),\n", StringComparison.Ordinal)
            .Replace("    medidas_correctivas TEXT CHECK (medidas_correctivas IS NULL OR (length(trim(medidas_correctivas)) > 0 AND length(medidas_correctivas) <= 2000)),\n", string.Empty, StringComparison.Ordinal)
            .Replace("    cerrado INTEGER NOT NULL DEFAULT 0 CHECK (cerrado IN (0, 1)),\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_per_verificacion_vinculo__solicitud_archivo_id ON per_verificacion_vinculo (solicitud_archivo_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_per_verificacion_vinculo__certificado_por_usuario_id ON per_verificacion_vinculo (certificado_por_usuario_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_per_socio_estado_hist__archivo_id ON per_socio_estado_hist (archivo_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_aho_bloqueo_ahorro__archivo_id ON aho_bloqueo_ahorro (archivo_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE UNIQUE INDEX uq_con_asiento_contable__revierte_activo ON con_asiento_contable (revierte_asiento_id) WHERE revierte_asiento_id IS NOT NULL AND estado <> 'ANULADO';\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE UNIQUE INDEX uq_rep_reporte_emitido__version_inicial ON rep_reporte_emitido (clase, tipo, COALESCE(estructura_id, ''), COALESCE(tipo_estado, ''), COALESCE(obligacion_id, ''), periodo_contable_id, fecha_corte) WHERE reemplaza_emision_id IS NULL AND estado <> 'GENERADO';\n", string.Empty, StringComparison.Ordinal)
            .Replace(", 'solicitud_archivo_id', NEW.solicitud_archivo_id, 'certificado_por', NEW.certificado_por, 'certificado_por_usuario_id', NEW.certificado_por_usuario_id", ", 'certificado_por', NEW.certificado_por", StringComparison.Ordinal)
            .Replace(", 'solicitud_archivo_id', OLD.solicitud_archivo_id, 'certificado_por', OLD.certificado_por, 'certificado_por_usuario_id', OLD.certificado_por_usuario_id", ", 'certificado_por', OLD.certificado_por", StringComparison.Ordinal)
            .Replace("'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id, 'archivo_id', NEW.archivo_id", "'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id", StringComparison.Ordinal)
            .Replace("'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id, 'archivo_id', OLD.archivo_id", "'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id", StringComparison.Ordinal)
            .Replace("'levantamiento_numero', NEW.levantamiento_numero, 'archivo_id', NEW.archivo_id", "'levantamiento_numero', NEW.levantamiento_numero", StringComparison.Ordinal)
            .Replace("'levantamiento_numero', OLD.levantamiento_numero, 'archivo_id', OLD.archivo_id", "'levantamiento_numero', OLD.levantamiento_numero", StringComparison.Ordinal)
            .Replace(", 'medidas_correctivas', NEW.medidas_correctivas, 'cerrado', NEW.cerrado", string.Empty, StringComparison.Ordinal)
            .Replace(", 'medidas_correctivas', OLD.medidas_correctivas, 'cerrado', OLD.cerrado", string.Empty, StringComparison.Ordinal)
            .Replace(", solicitud_archivo_id, certificado_por, certificado_por_usuario_id,", ", certificado_por,", StringComparison.Ordinal)
            .Replace(", resolucion_id, autorizacion_id, archivo_id ", ", resolucion_id ", StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_aud_incidente_seguridad__inmutable_cerrado BEFORE UPDATE ON aud_incidente_seguridad\nWHEN OLD.cerrado = 1\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_incidente_seguridad: un incidente cerrado es inmutable'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_aud_solicitud_derecho_datos__respuesta_congelada BEFORE UPDATE OF respondida, resultado ON aud_solicitud_derecho_datos\nWHEN OLD.respondida IS NOT NULL\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_solicitud_derecho_datos: una solicitud ya respondida no puede modificarse'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_rep_reporte_emitido__envio_congelado BEFORE UPDATE OF enviado ON rep_reporte_emitido\nWHEN OLD.enviado IS NOT NULL AND NEW.enviado IS NOT OLD.enviado\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido: el registro de envio ya fue fijado y es inmutable'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_rep_reporte_emitido__acuse_congelado BEFORE UPDATE OF acuse_recibo, acuse_archivo_id ON rep_reporte_emitido\nWHEN OLD.acuse_recibo IS NOT NULL AND (NEW.acuse_recibo IS NOT OLD.acuse_recibo OR NEW.acuse_archivo_id IS NOT OLD.acuse_archivo_id)\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido: el acuse de recibo ya fue registrado y es inmutable'); END;\n", string.Empty, StringComparison.Ordinal);

    private static async Task<DatosHistoricosSolicitud> SembrarSolicitudHistoricaAsync(
        FabricaConexiones fabrica,
        bool incluirTambienPolitica)
    {
        var solicitudHistId = Guid.CreateVersion7().ToString("D");
        var socioHistId = Guid.CreateVersion7().ToString("D");
        var productoHistId = Guid.CreateVersion7().ToString("D");
        var versionManualHistId = Guid.CreateVersion7().ToString("D");
        var resolucionHistId = Guid.CreateVersion7().ToString("D");
        string? versionPoliticaHistId = incluirTambienPolitica ? Guid.CreateVersion7().ToString("D") : null;

        using var ambitoSistema = SesionActual.Establecer(
            SesionActual.UsuarioSistemaId,
            "sistema",
            SesionActual.SesionTecnicaSistemaId,
            []);
        using var cnPre = fabrica.AbrirAdministracionTecnica();

        if (incluirTambienPolitica)
        {
            var politicaId = Guid.CreateVersion7().ToString("D");
            await cnPre.ExecuteAsync(
                """
                INSERT INTO doc_politica_institucional (politica_id, codigo, ambito, nombre, estado)
                VALUES (@politicaId, 'POL-HIST-AMB', 'CREDITO', 'Política histórica ambigua', 'ACTIVA');
                INSERT INTO doc_version_politica (
                    version_politica_id, politica_id, numero_version, vigente_desde, vigente_hasta,
                    resumen_cambios, registrado_por, registrado_en
                ) VALUES (
                    @versionPoliticaId, @politicaId, 1, '2026-01-01', NULL,
                    'Versión histórica ambigua', @sistema, '2026-01-05T10:00:00.000Z'
                );
                """,
                new
                {
                    politicaId,
                    versionPoliticaId = versionPoliticaHistId,
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                });
        }

        await cnPre.ExecuteAsync(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionGobId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', 5, 5, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionGobId, 'RES-HIST-001', 'CREDITO', 'Resolución histórica', 5, 0, 0, 0);
            INSERT INTO pla_manual_interno (manual_id, tipo) VALUES (@manualId, 'CREDITO');
            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucionId, '2026-01-05');
            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@productoId, 'CREDITO', 'CRE-HIST', 'Crédito Histórico', 'EN_EVALUACION', 10000, @resolucionId, '2026-01-05');
            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalId, @productoId, 'Riesgo ordinario', 'BAJO', 'Capacidad de pago', @resolucionId, '2026-01-05');
            UPDATE cmp_producto_financiero SET evaluacion_riesgo_id = @evalId, estado = 'ACTIVO' WHERE producto_id = @productoId;
            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@productoId, @segmentoId, 'Crédito Histórico', 'FRANCES', 150000, 1000000, 24, 0, 0, @resolucionId);
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '1755990011', 'Socio', 'Historico',
                '1985-04-12', 'M', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 140000, 0, '2025-01-01T00:00:00.000Z'
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaId, 'SOC-HIST-001', '2025-01-05', 'ACTIVO', 0);
            """,
            new
            {
                organoId = Guid.CreateVersion7().ToString("D"),
                sesionGobId = Guid.CreateVersion7().ToString("D"),
                resolucionId = resolucionHistId,
                manualId = Guid.CreateVersion7().ToString("D"),
                versionManualId = versionManualHistId,
                productoId = productoHistId,
                evalId = Guid.CreateVersion7().ToString("D"),
                segmentoId = IdSegmentoConsumo.ToString("D"),
                personaId = Guid.CreateVersion7().ToString("D"),
                socioId = socioHistId,
            });

        if (incluirTambienPolitica)
        {
            await cnPre.ExecuteAsync(
                """
                INSERT INTO cre_solicitud_credito (
                    solicitud_id, socio_id, producto_id, version_manual_id, version_politica_id, monto, plazo_meses,
                    destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
                ) VALUES (
                    @solicitudId, @socioId, @productoId, @versionManualId, @versionPoliticaId, 475000, 18,
                    'Solicitud ambigua histórica', 52500, 47500, 1, @resolucionId, 'APROBADA'
                );
                """,
                new
                {
                    solicitudId = solicitudHistId,
                    socioId = socioHistId,
                    productoId = productoHistId,
                    versionManualId = versionManualHistId,
                    versionPoliticaId = versionPoliticaHistId,
                    resolucionId = resolucionHistId,
                });
        }
        else
        {
            await cnPre.ExecuteAsync(
                """
                INSERT INTO cre_solicitud_credito (
                    solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                    destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
                ) VALUES (
                    @solicitudId, @socioId, @productoId, @versionManualId, 475000, 18,
                    'Ampliación de taller artesanal', 52500, 47500, 1, @resolucionId, 'APROBADA'
                );
                """,
                new
                {
                    solicitudId = solicitudHistId,
                    socioId = socioHistId,
                    productoId = productoHistId,
                    versionManualId = versionManualHistId,
                    resolucionId = resolucionHistId,
                });
        }

        return new DatosHistoricosSolicitud(solicitudHistId, socioHistId, productoHistId, versionManualHistId, versionPoliticaHistId, resolucionHistId);
    }

    private static string NormalizarSql(string sql) =>
        string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string LeerRecursoEmbebido(string nombre)
    {
        using var flujo = typeof(FabricaConexiones).Assembly.GetManifestResourceStream(nombre)
            ?? throw new InvalidOperationException($"Recurso no encontrado: {nombre}");
        using var lector = new StreamReader(flujo);
        return lector.ReadToEnd();
    }

    private sealed record ServiciosCreditoPrueba(
        ServicioRecibirSolicitudDeCredito RecibirSolicitud,
        ServicioCompletarExpedienteDeCredito CompletarExpediente,
        ServicioAnalizarCapacidadDePago AnalizarCapacidad,
        ServicioAutorizacionesExternas AutorizacionesExternas,
        ServicioResolverSolicitudEnComite ResolverSolicitud,
        ServicioConcederCredito ConcederCredito);

    private sealed record EscenarioSinGobierno(
        Guid UsuarioId,
        Guid SesionId,
        Guid SocioId,
        Guid ProductoId,
        Guid? VersionPoliticaId);

    private sealed record DatosHistoricosSolicitud(
        string SolicitudId,
        string SocioId,
        string ProductoId,
        string VersionManualId,
        string? VersionPoliticaId,
        string ResolucionId);

    private sealed class FilaSolicitudCompleta
    {
        public string SolicitudId { get; init; } = string.Empty;
        public string SocioId { get; init; } = string.Empty;
        public string ProductoId { get; init; } = string.Empty;
        public string? VersionManualId { get; init; }
        public string? VersionPoliticaId { get; init; }
        public long Monto { get; init; }
        public long PlazoMeses { get; init; }
        public string Destino { get; init; } = string.Empty;
        public long CapacidadPago { get; init; }
        public long PctSobreActivos { get; init; }
        public long SocioEsDignatario { get; init; }
        public string? ResolucionId { get; init; }
        public string? AutorizacionId { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class RelojPrueba(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }

    private sealed class ContextoGrpcPrueba : Grpc.Core.ServerCallContext
    {
        protected override string MethodCore => "/sicafin.credito.v1.ServicioCredito/ResolverSolicitudConAutorizacionExterna";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1:50000";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(1);
        protected override Grpc.Core.Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => TestContext.Current.CancellationToken;
        protected override Grpc.Core.Metadata ResponseTrailersCore { get; } = [];
        protected override Grpc.Core.Status StatusCore { get; set; }
        protected override Grpc.Core.WriteOptions? WriteOptionsCore { get; set; }
        protected override Grpc.Core.AuthContext AuthContextCore { get; } = new("prueba", new Dictionary<string, List<Grpc.Core.AuthProperty>>());
        protected override Grpc.Core.ContextPropagationToken CreatePropagationTokenCore(Grpc.Core.ContextPropagationOptions? options) => throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Grpc.Core.Metadata responseHeaders) => Task.CompletedTask;
    }
}
