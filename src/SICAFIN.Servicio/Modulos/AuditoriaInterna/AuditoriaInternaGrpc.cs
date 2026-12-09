using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.AuditoriaInterna;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.AuditoriaInterna;

/// <summary>
/// Adaptador gRPC del módulo D14 Control y auditoría (<c>SCRUM-119 / CU-D14.1</c>,
/// <c>SCRUM-120 / CU-D14.2</c>, <c>SCRUM-121 / CU-D14.3</c> y <c>SCRUM-118 / CU-D14.4</c>);
/// traduce los mensajes de transporte y delega la lógica transaccional en los servicios de aplicación
/// sin acoplarse a <c>SICAFIN.Dominio</c>.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class AuditoriaInternaGrpc(
    ServicioPlanificarYEjecutarAuditoria servicio,
    ServicioSeguirPlanDeAccion? servicioSeguimiento = null,
    ServicioVerificarBitacoraYDocumentos? servicioVerificacion = null,
    ServicioRevisarCartera? servicioRevisionCartera = null)
    : ServicioAuditoriaInterna.ServicioAuditoriaInternaBase
{
    private readonly ServicioPlanificarYEjecutarAuditoria _servicio =
        servicio ?? throw new ArgumentNullException(nameof(servicio));

    private readonly ServicioSeguirPlanDeAccion? _servicioSeguimiento = servicioSeguimiento;
    private readonly ServicioVerificarBitacoraYDocumentos? _servicioVerificacion = servicioVerificacion;
    private readonly ServicioRevisarCartera? _servicioRevisionCartera = servicioRevisionCartera;

    /// <summary>Registra un auditor nuevo o actualiza su calificación SEPS (<c>SCRUM-119 CA-2</c>).</summary>
    public override async Task<RegistrarOActualizarAuditorRespuesta> RegistrarOActualizarAuditor(
        RegistrarOActualizarAuditorSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloRegistrarAuditor("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.PersonaId, out var personaId))
        {
            return FalloRegistrarAuditor("E-AUD-DATOS-AUDITOR", "El identificador de la persona no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.AuditorId, out var auditorId))
        {
            return FalloRegistrarAuditor("E-AUD-DATOS-AUDITOR", "El identificador del auditor no tiene el formato UUID requerido.", false);
        }

        var comando = new RegistrarOActualizarAuditorComando(
            comandoId,
            personaId,
            request.Tipo,
            request.RegistroCalificacionSeps,
            auditorId);

        var respuesta = await _servicio
            .RegistrarOActualizarAuditorParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloRegistrarAuditor(
                respuesta.Error?.Codigo ?? "E-AUD-AUDITOR",
                respuesta.Error?.Mensaje ?? "No se pudo registrar o actualizar el auditor.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new RegistrarOActualizarAuditorRespuesta
        {
            Exito = true,
            Auditor = new AuditorRegistradoContrato
            {
                AuditorId = datos.AuditorId.ToString("D"),
                PersonaId = datos.PersonaId.ToString("D"),
                Tipo = datos.Tipo,
                RegistroCalificacionSeps = datos.RegistroCalificacionSeps,
                FueActualizado = datos.FueActualizado,
            },
        };
    }

    /// <summary>Planifica el trabajo de control y abre la auditoría del período (<c>SCRUM-119 CA-1/CA-2/CA-3</c>).</summary>
    public override async Task<AbrirAuditoriaRespuesta> AbrirAuditoria(
        AbrirAuditoriaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloAbrirAuditoria("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.AuditorId, out var auditorId))
        {
            return FalloAbrirAuditoria("E-AUD-DATOS-AUDITOR", "El identificador del auditor no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.PersonaAuditorId, out var personaAuditorId))
        {
            return FalloAbrirAuditoria("E-AUD-DATOS-AUDITOR", "El identificador de la persona auditora no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.PlanControlId, out var planControlId))
        {
            return FalloAbrirAuditoria("E-AUD-DATOS-PLAN", "El identificador del plan de trabajo no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.ResolucionId, out var resolucionId))
        {
            return FalloAbrirAuditoria("E-AUD-DATOS-AUDITORIA", "El identificador de la resolución no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearFecha(request.PeriodoDesde, out var periodoDesde))
        {
            return FalloAbrirAuditoria("E-AUD-DATOS-AUDITORIA", "La fecha inicial del período debe tener formato ISO AAAA-MM-DD.", false);
        }

        if (!IntentarParsearFechaOpcional(request.PeriodoHasta, out var periodoHasta))
        {
            return FalloAbrirAuditoria("E-AUD-DATOS-AUDITORIA", "La fecha final del período debe tener formato ISO AAAA-MM-DD.", false);
        }

        var comando = new AbrirAuditoriaComando(
            comandoId,
            auditorId,
            personaAuditorId,
            string.IsNullOrWhiteSpace(request.TipoAuditor) ? null : request.TipoAuditor,
            string.IsNullOrWhiteSpace(request.RegistroCalificacionSeps) ? null : request.RegistroCalificacionSeps,
            request.TipoAuditoria,
            periodoDesde,
            periodoHasta,
            planControlId,
            request.HasPlanAnio ? request.PlanAnio : null,
            string.IsNullOrWhiteSpace(request.PlanActividades) ? null : request.PlanActividades,
            resolucionId,
            request.EsVerificacionIndependientePla,
            request.HasVerificacionPlaAnio ? request.VerificacionPlaAnio : null,
            string.IsNullOrWhiteSpace(request.VerificacionPlaConclusion) ? null : request.VerificacionPlaConclusion);

        var respuesta = await _servicio
            .AbrirAuditoriaParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloAbrirAuditoria(
                respuesta.Error?.Codigo ?? "E-AUD-AUDITORIA",
                respuesta.Error?.Mensaje ?? "No se pudo abrir la auditoría.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var contrato = new AuditoriaAbiertaContrato
        {
            AuditoriaId = datos.AuditoriaId.ToString("D"),
            AuditorId = datos.AuditorId.ToString("D"),
            PlanControlId = datos.PlanControlId?.ToString("D") ?? string.Empty,
            ResolucionId = datos.ResolucionId?.ToString("D") ?? string.Empty,
            TipoAuditoria = datos.TipoAuditoria,
            PeriodoDesde = datos.PeriodoDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PeriodoHasta = datos.PeriodoHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            VerificacionPlaId = datos.VerificacionPlaId?.ToString("D") ?? string.Empty,
            VerificacionPlaConclusion = datos.VerificacionPlaConclusion ?? string.Empty,
        };

        if (datos.VerificacionPlaAnio.HasValue)
        {
            contrato.VerificacionPlaAnio = datos.VerificacionPlaAnio.Value;
        }

        return new AbrirAuditoriaRespuesta
        {
            Exito = true,
            Auditoria = contrato,
        };
    }

    /// <summary>Registra un hallazgo con su criterio normativo y evidencia asociada (<c>SCRUM-119 CA-1</c>).</summary>
    public override async Task<RegistrarHallazgoRespuesta> RegistrarHallazgo(
        RegistrarHallazgoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloRegistrarHallazgo("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.AuditoriaId, out var auditoriaId))
        {
            return FalloRegistrarHallazgo("E-AUD-DATOS-AUDITORIA", "El identificador de la auditoría no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.ArticuloId, out var articuloId))
        {
            return FalloRegistrarHallazgo("E-AUD-DATOS-HALLAZGO", "El identificador del artículo normativo no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.EvidenciaArchivoId, out var evidenciaArchivoId))
        {
            return FalloRegistrarHallazgo("E-AUD-DATOS-EVIDENCIA", "El identificador del archivo de evidencia no tiene el formato UUID requerido.", false);
        }

        var comando = new RegistrarHallazgoComando(
            comandoId,
            auditoriaId,
            request.Titulo,
            request.Condicion,
            request.Criterio,
            articuloId,
            request.Riesgo,
            request.Recomendacion,
            evidenciaArchivoId);

        var respuesta = await _servicio
            .RegistrarHallazgoParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloRegistrarHallazgo(
                respuesta.Error?.Codigo ?? "E-AUD-HALLAZGO",
                respuesta.Error?.Mensaje ?? "No se pudo registrar el hallazgo de auditoría.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new RegistrarHallazgoRespuesta
        {
            Exito = true,
            Hallazgo = new HallazgoRegistradoContrato
            {
                HallazgoId = datos.HallazgoId.ToString("D"),
                AuditoriaId = datos.AuditoriaId.ToString("D"),
                Titulo = datos.Titulo,
                Condicion = datos.Condicion,
                Criterio = datos.Criterio,
                ArticuloId = datos.ArticuloId.ToString("D"),
                Riesgo = datos.Riesgo,
                Recomendacion = datos.Recomendacion,
                EvidenciaId = datos.EvidenciaId.ToString("D"),
                EvidenciaArchivoId = datos.EvidenciaArchivoId?.ToString("D") ?? string.Empty,
            },
        };
    }

    /// <summary>Emite el informe final y opinión de una auditoría (<c>SCRUM-119</c>).</summary>
    public override async Task<EmitirInformeAuditoriaRespuesta> EmitirInformeAuditoria(
        EmitirInformeAuditoriaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloEmitirInforme("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.AuditoriaId, out var auditoriaId))
        {
            return FalloEmitirInforme("E-AUD-DATOS-AUDITORIA", "El identificador de la auditoría no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearFecha(request.PeriodoHasta, out var periodoHasta))
        {
            return FalloEmitirInforme("E-AUD-DATOS-AUDITORIA", "La fecha final del período debe tener formato ISO AAAA-MM-DD.", false);
        }

        if (!IntentarParsearUuidOpcional(request.ArchivoInformeId, out var archivoInformeId))
        {
            return FalloEmitirInforme("E-AUD-DATOS-AUDITORIA", "El identificador del archivo del informe no tiene el formato UUID requerido.", false);
        }

        var comando = new EmitirInformeAuditoriaComando(
            comandoId,
            auditoriaId,
            periodoHasta,
            request.Opinion,
            archivoInformeId);

        var respuesta = await _servicio
            .EmitirInformeAuditoriaParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloEmitirInforme(
                respuesta.Error?.Codigo ?? "E-AUD-INFORME",
                respuesta.Error?.Mensaje ?? "No se pudo emitir el informe de auditoría.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new EmitirInformeAuditoriaRespuesta
        {
            Exito = true,
            Informe = new InformeAuditoriaEmitidoContrato
            {
                AuditoriaId = datos.AuditoriaId.ToString("D"),
                PeriodoDesde = datos.PeriodoDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                PeriodoHasta = datos.PeriodoHasta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Opinion = datos.Opinion,
                ArchivoInformeId = datos.ArchivoInformeId?.ToString("D") ?? string.Empty,
            },
        };
    }

    /// <summary>Consulta en solo lectura el detalle completo de una auditoría.</summary>
    public override async Task<ConsultarAuditoriaRespuesta> ConsultarAuditoria(
        ConsultarAuditoriaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.AuditoriaId, out var auditoriaId))
        {
            return FalloConsultarAuditoria("E-AUD-DATOS-AUDITORIA", "El identificador de la auditoría no tiene el formato UUID requerido.", false);
        }

        var respuesta = await _servicio
            .ConsultarAuditoriaParaServicio(auditoriaId, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloConsultarAuditoria(
                respuesta.Error?.Codigo ?? "E-AUD-CONSULTA",
                respuesta.Error?.Mensaje ?? "No se pudo consultar la auditoría.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var contrato = new AuditoriaDetalleContrato
        {
            AuditoriaId = datos.AuditoriaId.ToString("D"),
            AuditorId = datos.AuditorId.ToString("D"),
            PlanControlId = datos.PlanControlId?.ToString("D") ?? string.Empty,
            PlanActividades = datos.PlanActividades ?? string.Empty,
            ResolucionId = datos.ResolucionId?.ToString("D") ?? string.Empty,
            TipoAuditoria = datos.TipoAuditoria,
            PeriodoDesde = datos.PeriodoDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PeriodoHasta = datos.PeriodoHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            Opinion = datos.Opinion ?? string.Empty,
            ArchivoInformeId = datos.ArchivoInformeId?.ToString("D") ?? string.Empty,
            VerificacionPlaId = datos.VerificacionPlaId?.ToString("D") ?? string.Empty,
            VerificacionPlaConclusion = datos.VerificacionPlaConclusion ?? string.Empty,
        };

        if (datos.PlanAnio.HasValue)
        {
            contrato.PlanAnio = datos.PlanAnio.Value;
        }

        if (datos.VerificacionPlaAnio.HasValue)
        {
            contrato.VerificacionPlaAnio = datos.VerificacionPlaAnio.Value;
        }

        foreach (var h in datos.Hallazgos)
        {
            var hallazgoContrato = new HallazgoAuditoriaContrato
            {
                HallazgoId = h.HallazgoId.ToString("D"),
                Titulo = h.Titulo,
                Condicion = h.Condicion,
                Criterio = h.Criterio,
                ArticuloId = h.ArticuloId.ToString("D"),
                Riesgo = h.Riesgo,
                Recomendacion = h.Recomendacion,
            };

            foreach (var ev in h.Evidencias)
            {
                hallazgoContrato.Evidencias.Add(new EvidenciaAuditoriaContrato
                {
                    EvidenciaId = ev.EvidenciaId.ToString("D"),
                    ArchivoId = ev.ArchivoId?.ToString("D") ?? string.Empty,
                });
            }

            contrato.Hallazgos.Add(hallazgoContrato);
        }

        return new ConsultarAuditoriaRespuesta
        {
            Exito = true,
            Auditoria = contrato,
        };
    }

    /// <summary>Registra el compromiso de un plan de acción correctivo sobre un hallazgo (<c>SCRUM-120 CA-1</c>).</summary>
    public override async Task<ComprometerPlanAccionRespuesta> ComprometerPlanAccion(
        ComprometerPlanAccionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioSeguimiento is null)
        {
            return FalloComprometerPlan("E-AUD-SERVICIO", "El servicio de seguimiento de planes de acción no está configurado.", true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloComprometerPlan("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.HallazgoId, out var hallazgoId))
        {
            return FalloComprometerPlan("E-AUD-DATOS-PLAN-ACCION", "El identificador del hallazgo no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.ResponsableId, out var responsableId))
        {
            return FalloComprometerPlan("E-AUD-DATOS-PLAN-ACCION", "El identificador del responsable no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearFechaOpcional(request.FechaCompromiso, out var fechaCompromiso))
        {
            return FalloComprometerPlan("E-AUD-DATOS-PLAN-ACCION", "La fecha de compromiso debe tener formato ISO AAAA-MM-DD.", false);
        }

        var comando = new ComprometerPlanAccionComando(
            comandoId,
            hallazgoId,
            request.Accion,
            responsableId,
            fechaCompromiso);

        var respuesta = await _servicioSeguimiento
            .ComprometerAccionParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloComprometerPlan(
                respuesta.Error?.Codigo ?? "E-AUD-PLAN-ACCION",
                respuesta.Error?.Mensaje ?? "No se pudo comprometer el plan de acción.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new ComprometerPlanAccionRespuesta
        {
            Exito = true,
            Plan = new PlanAccionComprometidoContrato
            {
                PlanAccionId = datos.PlanAccionId.ToString("D"),
                HallazgoId = datos.HallazgoId.ToString("D"),
                Accion = datos.Accion,
                ResponsableId = datos.ResponsableId.ToString("D"),
                FechaCompromiso = datos.FechaCompromiso?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                Estado = datos.Estado,
            },
        };
    }

    /// <summary>Registra un avance de seguimiento y actualiza el estado del plan de acción (<c>SCRUM-120 CA-1</c>).</summary>
    public override async Task<RegistrarSeguimientoPlanAccionRespuesta> RegistrarSeguimientoPlanAccion(
        RegistrarSeguimientoPlanAccionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioSeguimiento is null)
        {
            return FalloRegistrarSeguimiento("E-AUD-SERVICIO", "El servicio de seguimiento de planes de acción no está configurado.", true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloRegistrarSeguimiento("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.PlanAccionId, out var planAccionId))
        {
            return FalloRegistrarSeguimiento("E-AUD-DATOS-SEGUIMIENTO", "El identificador del plan de acción no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearFecha(request.Fecha, out var fecha))
        {
            return FalloRegistrarSeguimiento("E-AUD-DATOS-SEGUIMIENTO", "La fecha del seguimiento debe tener formato ISO AAAA-MM-DD.", false);
        }

        if (!IntentarParsearUuidOpcional(request.EvidenciaArchivoId, out var evidenciaArchivoId))
        {
            return FalloRegistrarSeguimiento("E-AUD-DATOS-EVIDENCIA", "El identificador del archivo de evidencia no tiene el formato UUID requerido.", false);
        }

        var comando = new RegistrarSeguimientoPlanAccionComando(
            comandoId,
            planAccionId,
            fecha,
            request.Avance,
            evidenciaArchivoId);

        var respuesta = await _servicioSeguimiento
            .SeguirParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloRegistrarSeguimiento(
                respuesta.Error?.Codigo ?? "E-AUD-SEGUIMIENTO",
                respuesta.Error?.Mensaje ?? "No se pudo registrar el seguimiento del plan de acción.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new RegistrarSeguimientoPlanAccionRespuesta
        {
            Exito = true,
            Seguimiento = new SeguimientoPlanAccionRegistradoContrato
            {
                SeguimientoId = datos.SeguimientoId.ToString("D"),
                PlanAccionId = datos.PlanAccionId.ToString("D"),
                HallazgoId = datos.HallazgoId.ToString("D"),
                Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Avance = datos.Avance,
                VerificadoPor = datos.VerificadoPor?.ToString("D") ?? string.Empty,
                EstadoPlan = datos.EstadoPlan,
                EvidenciaId = datos.EvidenciaId?.ToString("D") ?? string.Empty,
                EvidenciaArchivoId = datos.EvidenciaArchivoId?.ToString("D") ?? string.Empty,
            },
        };
    }

    /// <summary>Consulta en solo lectura el detalle de un plan de acción con sus seguimientos y evidencias.</summary>
    public override async Task<ConsultarPlanAccionRespuesta> ConsultarPlanAccion(
        ConsultarPlanAccionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioSeguimiento is null)
        {
            return FalloConsultarPlan("E-AUD-SERVICIO", "El servicio de seguimiento de planes de acción no está configurado.", true);
        }

        if (!IntentarParsearUuid(request.PlanAccionId, out var planAccionId))
        {
            return FalloConsultarPlan("E-AUD-DATOS-PLAN-ACCION", "El identificador del plan de acción no tiene el formato UUID requerido.", false);
        }

        var respuesta = await _servicioSeguimiento
            .ConsultarPlanAccionParaServicio(planAccionId, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloConsultarPlan(
                respuesta.Error?.Codigo ?? "E-AUD-CONSULTA",
                respuesta.Error?.Mensaje ?? "No se pudo consultar el plan de acción.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var contrato = new PlanAccionDetalleContrato
        {
            PlanAccionId = datos.PlanAccionId.ToString("D"),
            HallazgoId = datos.HallazgoId.ToString("D"),
            Accion = datos.Accion,
            ResponsableId = datos.ResponsableId.ToString("D"),
            FechaCompromiso = datos.FechaCompromiso?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            Estado = datos.Estado,
        };

        foreach (var s in datos.Seguimientos)
        {
            contrato.Seguimientos.Add(new SeguimientoPlanAccionContrato
            {
                SeguimientoId = s.SeguimientoId.ToString("D"),
                Fecha = s.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Avance = s.Avance,
                VerificadoPor = s.VerificadoPor?.ToString("D") ?? string.Empty,
            });
        }

        foreach (var e in datos.Evidencias)
        {
            contrato.Evidencias.Add(new EvidenciaAuditoriaContrato
            {
                EvidenciaId = e.EvidenciaId.ToString("D"),
                ArchivoId = e.ArchivoId?.ToString("D") ?? string.Empty,
            });
        }

        return new ConsultarPlanAccionRespuesta
        {
            Exito = true,
            Plan = contrato,
        };
    }

    /// <summary>
    /// Verifica en solo lectura la cadena SHA-256 de la bitácora, los sellos y la muestra de
    /// documentos digitales (<c>SCRUM-118 / CU-D14.4</c>).
    /// </summary>
    public override async Task<VerificarBitacoraYDocumentosRespuesta> VerificarBitacoraYDocumentos(
        VerificarBitacoraYDocumentosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioVerificacion is null)
        {
            return FalloVerificarBitacoraYDocumentos(
                "E-AUD-SERVICIO",
                "El servicio de verificación de bitácora y documentos no está configurado.",
                true);
        }

        var archivoIds = new List<Guid>(request.ArchivoIds.Count);
        foreach (var textoId in request.ArchivoIds)
        {
            if (!IntentarParsearUuid(textoId, out var archivoId))
            {
                return FalloVerificarBitacoraYDocumentos(
                    "E-AUD-DATOS-EVIDENCIA",
                    "Uno o más identificadores de archivo digital no tienen el formato UUID requerido.",
                    false);
            }

            archivoIds.Add(archivoId);
        }

        var consulta = new VerificarBitacoraYDocumentosConsulta(
            EventoDesde: request.HasEventoDesde ? request.EventoDesde : null,
            EventoHasta: request.HasEventoHasta ? request.EventoHasta : null,
            ArchivoIds: archivoIds,
            TamanoMuestraDocumentos: request.HasTamanoMuestraDocumentos ? request.TamanoMuestraDocumentos : 25L,
            VerificarSellos: !request.HasVerificarSellos || request.VerificarSellos);

        var respuesta = await _servicioVerificacion
            .VerificarParaServicio(consulta, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloVerificarBitacoraYDocumentos(
                respuesta.Error?.Codigo ?? "E-AUD-VERIFICACION",
                respuesta.Error?.Mensaje ?? "No se pudo verificar la integridad de la bitácora y los documentos.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var dictamen = new DictamenIntegridadAuditoriaContrato
        {
            EsIntegro = datos.EsIntegro,
            CadenaBitacoraIntegra = datos.CadenaBitacoraIntegra,
            VistaCadenaRotaVacia = datos.VistaCadenaRotaVacia,
            SellosIntegros = datos.SellosIntegros,
            DocumentosIntegros = datos.DocumentosIntegros,
            CantidadEventosVerificados = datos.CantidadEventosVerificados,
            UltimoHashActual = datos.UltimoHashActual ?? string.Empty,
            CantidadSellosVerificados = datos.CantidadSellosVerificados,
            CantidadDocumentosVerificados = datos.CantidadDocumentosVerificados,
        };

        if (datos.PrimerEventoId.HasValue)
        {
            dictamen.PrimerEventoId = datos.PrimerEventoId.Value;
        }

        if (datos.UltimoEventoId.HasValue)
        {
            dictamen.UltimoEventoId = datos.UltimoEventoId.Value;
        }

        dictamen.EventosEnVistaCadenaRota.AddRange(datos.EventosEnVistaCadenaRota);

        foreach (var item in datos.InconsistenciasCadena)
        {
            dictamen.InconsistenciasCadena.Add(new EventoCadenaRotaContrato
            {
                EventoId = item.EventoId,
                Motivo = item.Motivo,
            });
        }

        foreach (var s in datos.Sellos)
        {
            dictamen.Sellos.Add(new SelloVerificadoContrato
            {
                SelloId = s.SelloId.ToString("D"),
                Fecha = s.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EventoDesde = s.EventoDesde,
                EventoHasta = s.EventoHasta,
                CantidadEventos = s.CantidadEventos,
                HashRaizEsperado = s.HashRaizEsperado,
                HashRaizCalculado = s.HashRaizCalculado ?? string.Empty,
                Integro = s.Integro,
                Motivo = s.Motivo ?? string.Empty,
            });
        }

        foreach (var d in datos.Documentos)
        {
            var docContrato = new DocumentoVerificadoContrato
            {
                ArchivoId = d.ArchivoId.ToString("D"),
                Nombre = d.Nombre,
                HuellaEsperada = d.HuellaEsperada,
                HuellaCalculada = d.HuellaCalculada ?? string.Empty,
                TamanoEsperadoBytes = d.TamanoEsperadoBytes,
                ExisteEnDisco = d.ExisteEnDisco,
                Integro = d.Integro,
                Motivo = d.Motivo ?? string.Empty,
            };

            if (d.TamanoCalculadoBytes.HasValue)
            {
                docContrato.TamanoCalculadoBytes = d.TamanoCalculadoBytes.Value;
            }

            dictamen.Documentos.Add(docContrato);
        }

        return new VerificarBitacoraYDocumentosRespuesta
        {
            Exito = true,
            Dictamen = dictamen,
        };
    }

    /// <summary>Selecciona en solo lectura la muestra priorizada de cartera de un período (<c>SCRUM-121 / CU-D14.3</c>).</summary>
    public override async Task<SeleccionarMuestraCarteraRespuesta> SeleccionarMuestraCartera(
        SeleccionarMuestraCarteraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioRevisionCartera is null)
        {
            return FalloSeleccionarMuestra("E-AUD-SERVICIO", "El servicio de revisión de cartera no está configurado.", true);
        }

        if (!IntentarParsearFecha(request.FechaDesde, out var fechaDesde))
        {
            return FalloSeleccionarMuestra("E-AUD-DATOS-REVISION-CARTERA", "La fecha inicial del período debe tener formato ISO AAAA-MM-DD.", false);
        }

        if (!IntentarParsearFecha(request.FechaHasta, out var fechaHasta))
        {
            return FalloSeleccionarMuestra("E-AUD-DATOS-REVISION-CARTERA", "La fecha final del período debe tener formato ISO AAAA-MM-DD.", false);
        }

        var consulta = new SeleccionarMuestraCarteraConsulta(
            fechaDesde,
            fechaHasta,
            request.HasTamanoMuestra ? request.TamanoMuestra : 25);

        var respuesta = await _servicioRevisionCartera
            .SeleccionarMuestraCarteraParaServicio(consulta, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloSeleccionarMuestra(
                respuesta.Error?.Codigo ?? "E-AUD-MUESTRA-CARTERA",
                respuesta.Error?.Mensaje ?? "No se pudo seleccionar la muestra de cartera.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var muestra = new MuestraCarteraContrato
        {
            FechaDesde = datos.FechaDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaHasta = datos.FechaHasta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TotalCreditosPeriodo = datos.TotalCreditosPeriodo,
            MorosidadAmpliada = datos.MorosidadAmpliada,
            CoberturaProvisiones = datos.CoberturaProvisiones,
        };

        foreach (var e in datos.Elementos)
        {
            muestra.Elementos.Add(new ElementoMuestraCarteraContrato
            {
                ExpedienteCreditoId = e.ExpedienteCreditoId.ToString("D"),
                CreditoId = e.CreditoId.ToString("D"),
                NumeroOperacion = e.NumeroOperacion,
                SocioId = e.SocioId.ToString("D"),
                FechaConcesion = e.FechaConcesion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                SaldoCapital = e.SaldoCapital,
                DiasMora = e.DiasMora,
                EstadoCartera = e.EstadoCartera,
                EstadoExpediente = e.EstadoExpediente,
                EsVinculado = e.EsVinculado,
                CantidadExcepciones = e.CantidadExcepciones,
                TieneConflictoInteresAprobacion = e.TieneConflictoInteresAprobacion,
                ResultadoSugerido = e.ResultadoSugerido,
                ObservacionesSugeridas = e.ObservacionesSugeridas,
            });
        }

        return new SeleccionarMuestraCarteraRespuesta
        {
            Exito = true,
            Muestra = muestra,
        };
    }

    /// <summary>Registra la revisión periódica de cartera y el resultado de cada expediente revisado (<c>SCRUM-121 CA-1</c>).</summary>
    public override async Task<RevisarCarteraRespuesta> RevisarCartera(
        RevisarCarteraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioRevisionCartera is null)
        {
            return FalloRevisarCartera("E-AUD-SERVICIO", "El servicio de revisión de cartera no está configurado.", true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloRevisarCartera("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearFecha(request.FechaDesde, out var fechaDesde))
        {
            return FalloRevisarCartera("E-AUD-DATOS-REVISION-CARTERA", "La fecha inicial del período debe tener formato ISO AAAA-MM-DD.", false);
        }

        if (!IntentarParsearFecha(request.FechaHasta, out var fechaHasta))
        {
            return FalloRevisarCartera("E-AUD-DATOS-REVISION-CARTERA", "La fecha de corte debe tener formato ISO AAAA-MM-DD.", false);
        }

        var expedientes = new List<ExpedienteRevisadoEntrada>(request.Expedientes.Count);
        foreach (var item in request.Expedientes)
        {
            if (!IntentarParsearUuid(item.ExpedienteCreditoId, out var expedienteId))
            {
                return FalloRevisarCartera("E-AUD-DATOS-REVISION-EXPEDIENTE", "Uno o más identificadores de expediente no tienen el formato UUID requerido.", false);
            }

            expedientes.Add(new ExpedienteRevisadoEntrada(
                expedienteId,
                item.Resultado,
                string.IsNullOrWhiteSpace(item.Observaciones) ? null : item.Observaciones));
        }

        var comando = new RevisarCarteraComando(
            comandoId,
            request.Periodicidad,
            fechaDesde,
            fechaHasta,
            request.Conclusiones,
            expedientes,
            request.HasMorosidadAmpliada ? request.MorosidadAmpliada : null,
            request.HasCoberturaProvisiones ? request.CoberturaProvisiones : null);

        var respuesta = await _servicioRevisionCartera
            .RevisarCarteraParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloRevisarCartera(
                respuesta.Error?.Codigo ?? "E-AUD-REVISION-CARTERA",
                respuesta.Error?.Mensaje ?? "No se pudo registrar la revisión de cartera.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var d = respuesta.Datos;
        return new RevisarCarteraRespuesta
        {
            Exito = true,
            Revision = MapearRevisionCartera(
                d.RevisionCarteraId,
                d.Periodicidad,
                d.FechaCorte,
                d.MorosidadAmpliada,
                d.CoberturaProvisiones,
                d.Conclusiones,
                d.RevisadoPor,
                d.Expedientes),
        };
    }

    /// <summary>Consulta en solo lectura el detalle de una revisión de cartera registrada.</summary>
    public override async Task<ConsultarRevisionCarteraRespuesta> ConsultarRevisionCartera(
        ConsultarRevisionCarteraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioRevisionCartera is null)
        {
            return FalloConsultarRevisionCartera("E-AUD-SERVICIO", "El servicio de revisión de cartera no está configurado.", true);
        }

        if (!IntentarParsearUuid(request.RevisionCarteraId, out var revisionCarteraId))
        {
            return FalloConsultarRevisionCartera("E-AUD-DATOS-REVISION-CARTERA", "El identificador de la revisión de cartera no tiene el formato UUID requerido.", false);
        }

        var respuesta = await _servicioRevisionCartera
            .ConsultarRevisionCarteraParaServicio(revisionCarteraId, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloConsultarRevisionCartera(
                respuesta.Error?.Codigo ?? "E-AUD-CONSULTA",
                respuesta.Error?.Mensaje ?? "No se pudo consultar la revisión de cartera.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var d = respuesta.Datos;
        return new ConsultarRevisionCarteraRespuesta
        {
            Exito = true,
            Revision = MapearRevisionCartera(
                d.RevisionCarteraId,
                d.Periodicidad,
                d.FechaCorte,
                d.MorosidadAmpliada,
                d.CoberturaProvisiones,
                d.Conclusiones,
                d.RevisadoPor,
                d.Expedientes),
        };
    }

    private static bool IntentarParsearUuid(string? texto, out Guid valor) =>
        Guid.TryParseExact(texto?.Trim(), "D", out valor) && valor != Guid.Empty;

    private static bool IntentarParsearUuidOpcional(string? texto, out Guid? valor)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            valor = null;
            return true;
        }

        if (IntentarParsearUuid(texto, out var parsed))
        {
            valor = parsed;
            return true;
        }

        valor = null;
        return false;
    }

    private static bool IntentarParsearFecha(string? texto, out DateOnly fecha) =>
        DateOnly.TryParseExact(
            texto?.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out fecha);

    private static bool IntentarParsearFechaOpcional(string? texto, out DateOnly? fecha)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            fecha = null;
            return true;
        }

        if (IntentarParsearFecha(texto, out var parsed))
        {
            fecha = parsed;
            return true;
        }

        fecha = null;
        return false;
    }

    private static Error CrearError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Codigo = codigo,
            Mensaje = mensaje,
            Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
        };

    private static RegistrarOActualizarAuditorRespuesta FalloRegistrarAuditor(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static AbrirAuditoriaRespuesta FalloAbrirAuditoria(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RegistrarHallazgoRespuesta FalloRegistrarHallazgo(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static EmitirInformeAuditoriaRespuesta FalloEmitirInforme(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static ConsultarAuditoriaRespuesta FalloConsultarAuditoria(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static ComprometerPlanAccionRespuesta FalloComprometerPlan(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RegistrarSeguimientoPlanAccionRespuesta FalloRegistrarSeguimiento(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static ConsultarPlanAccionRespuesta FalloConsultarPlan(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static VerificarBitacoraYDocumentosRespuesta FalloVerificarBitacoraYDocumentos(
        string codigo,
        string mensaje,
        bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static SeleccionarMuestraCarteraRespuesta FalloSeleccionarMuestra(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RevisarCarteraRespuesta FalloRevisarCartera(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static ConsultarRevisionCarteraRespuesta FalloConsultarRevisionCartera(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RevisionCarteraContrato MapearRevisionCartera(
        Guid revisionCarteraId,
        string periodicidad,
        DateOnly fechaCorte,
        long morosidadAmpliada,
        long coberturaProvisiones,
        string conclusiones,
        Guid revisadoPor,
        IReadOnlyList<RevisionExpedienteDto> expedientes)
    {
        var contrato = new RevisionCarteraContrato
        {
            RevisionCarteraId = revisionCarteraId.ToString("D"),
            Periodicidad = periodicidad,
            FechaCorte = fechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            MorosidadAmpliada = morosidadAmpliada,
            CoberturaProvisiones = coberturaProvisiones,
            Conclusiones = conclusiones,
            RevisadoPor = revisadoPor.ToString("D"),
        };

        foreach (var e in expedientes)
        {
            contrato.Expedientes.Add(new RevisionExpedienteContrato
            {
                ExpedienteCreditoId = e.ExpedienteCreditoId.ToString("D"),
                Resultado = e.Resultado,
                Observaciones = e.Observaciones ?? string.Empty,
            });
        }

        return contrato;
    }
}
