using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.RiesgoCrediticio;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.RiesgoCrediticio;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.RiesgoCrediticio;

/// <summary>
/// Adaptador gRPC del módulo D7 Riesgo y provisiones
/// (<c>SCRUM-97</c>, <c>SCRUM-99</c>, <c>SCRUM-100</c>, <c>SCRUM-101</c>);
/// traduce los mensajes de transporte y delega sin acoplarse a <c>SICAFIN.Dominio</c>.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class RiesgoYProvisionesGrpc(
    ServicioCalificarYProvisionarCartera servicioCartera,
    ServicioCalificarOtrosActivosDeRiesgo servicioOtrosActivos,
    ServicioElaborarInformeDeCalificacion servicioInforme,
    ServicioCastigarCredito servicioCastigo)
    : ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesBase
{
    /// <summary>Califica y provisiona la cartera vigente al corte (<c>SCRUM-97 / CU-D7.1</c>).</summary>
    public override async Task<CalificarCarteraRespuesta> CalificarCartera(
        CalificarCarteraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new() { Exito = false, Error = CrearError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false) };
        }

        if (!IntentarParsearFecha(request.FechaCorte, out var fechaCorte))
        {
            return new() { Exito = false, Error = CrearError("E-CRE-CORTE-FECHA", "La fecha de corte debe tener formato ISO AAAA-MM-DD.", false) };
        }

        var res = await servicioCartera
            .CalificarCartera(
                new CalificarCarteraComando(
                    comandoId,
                    fechaCorte,
                    string.IsNullOrWhiteSpace(request.Glosa) ? null : request.Glosa),
                context.CancellationToken)
            .ConfigureAwait(false);

        if (res.EsFallo || res.Datos is null)
        {
            return new()
            {
                Exito = false,
                Error = CrearError(
                    res.Error?.Codigo ?? "E-CRE-CALIFICACION",
                    res.Error?.Mensaje ?? "No se pudo calificar y provisionar la cartera.",
                    res.Error?.EsTecnico ?? false),
            };
        }

        var d = res.Datos;
        var contrato = new CalificacionCarteraContrato
        {
            FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PeriodoContableId = d.PeriodoContableId.ToString("D"),
            TotalCreditosCalificados = d.TotalCreditosCalificados,
            SaldoTotal = new Dinero { Centavos = d.SaldoTotalCentavos },
            CoberturaAutoliquidableTotal = new Dinero { Centavos = d.CoberturaAutoliquidableTotalCentavos },
            BaseProvisionTotal = new Dinero { Centavos = d.BaseProvisionTotalCentavos },
            ProvisionRequeridaTotal = new Dinero { Centavos = d.ProvisionRequeridaTotalCentavos },
            ProvisionConstituidaTotal = new Dinero { Centavos = d.ProvisionConstituidaTotalCentavos },
            ProvisionContabilizada = new Dinero { Centavos = d.ProvisionContabilizadaCentavos },
            AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
            NumeroAsiento = d.NumeroAsiento ?? string.Empty,
            ContabilizadoConAprobacionDirectivo = d.ContabilizadoConAprobacionDirectivo,
        };

        foreach (var item in d.ResumenPorCategoria)
        {
            contrato.ResumenPorCategoria.Add(new ResumenCategoriaCarteraContrato
            {
                Categoria = item.Categoria,
                CantidadCreditos = item.CantidadCreditos,
                SaldoTotal = new Dinero { Centavos = item.SaldoTotalCentavos },
                BaseProvision = new Dinero { Centavos = item.BaseProvisionCentavos },
                ProvisionRequerida = new Dinero { Centavos = item.ProvisionRequeridaCentavos },
                ProvisionConstituida = new Dinero { Centavos = item.ProvisionConstituidaCentavos },
            });
        }

        return new CalificarCarteraRespuesta { Exito = true, Calificacion = contrato };
    }

    /// <summary>Califica y provisiona un activo de riesgo distinto de cartera (<c>SCRUM-99 / CU-D7.2</c>).</summary>
    public override async Task<CalificarOtroActivoRespuesta> CalificarOtroActivo(
        CalificarOtroActivoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId)
            || !IntentarParsearFecha(request.FechaCorte, out var fechaCorte)
            || !IntentarParsearUuid(request.CuentaContableId, out var cuentaContableId)
            || !IntentarParsearFechaOpcional(request.FechaExigibilidad, out var fechaExigibilidad)
            || !IntentarParsearUuidOpcional(request.InversionId, out var inversionId)
            || !IntentarParsearUuidOpcional(request.DacionId, out var dacionId))
        {
            return new() { Exito = false, Error = CrearError("E-COM-SOLICITUD", "Revise las fechas y los identificadores UUID enviados.", false) };
        }

        var res = await servicioOtrosActivos
            .CalificarActivo(
                new CalificarOtroActivoComando(
                    comandoId,
                    fechaCorte,
                    request.TipoActivo,
                    cuentaContableId,
                    request.Saldo?.Centavos ?? 0L,
                    request.DiasMora,
                    fechaExigibilidad,
                    inversionId,
                    dacionId,
                    string.IsNullOrWhiteSpace(request.Referencia) ? null : request.Referencia,
                    string.IsNullOrWhiteSpace(request.CategoriaCualitativa) ? null : request.CategoriaCualitativa,
                    request.Exento,
                    string.IsNullOrWhiteSpace(request.Fundamento) ? null : request.Fundamento,
                    request.TieneProvisionManual ? request.ProvisionConstituidaManual?.Centavos ?? 0L : null),
                context.CancellationToken)
            .ConfigureAwait(false);

        if (res.EsFallo || res.Datos is null)
        {
            return new()
            {
                Exito = false,
                Error = CrearError(
                    res.Error?.Codigo ?? "E-CRE-ACTIVO",
                    res.Error?.Mensaje ?? "No se pudo calificar el activo de riesgo.",
                    res.Error?.EsTecnico ?? false),
            };
        }

        var d = res.Datos;
        return new CalificarOtroActivoRespuesta
        {
            Exito = true,
            Calificacion = new CalificacionOtroActivoContrato
            {
                CalificacionActivoId = d.CalificacionActivoId.ToString("D"),
                PeriodoContableId = d.PeriodoContableId.ToString("D"),
                FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                TipoActivo = d.TipoActivo,
                CuentaContableId = d.CuentaContableId.ToString("D"),
                InversionId = d.InversionId?.ToString("D") ?? string.Empty,
                DacionId = d.DacionId?.ToString("D") ?? string.Empty,
                Referencia = d.Referencia ?? string.Empty,
                FechaExigibilidad = d.FechaExigibilidad?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                DiasMora = d.DiasMora,
                Categoria = d.Categoria,
                PoliticaProvisionId = d.PoliticaProvisionId.ToString("D"),
                Exento = d.Exento,
                Fundamento = d.Fundamento ?? string.Empty,
                Saldo = new Dinero { Centavos = d.SaldoCentavos },
                ProvisionRequerida = new Dinero { Centavos = d.ProvisionRequeridaCentavos },
                ProvisionConstituida = new Dinero { Centavos = d.ProvisionConstituidaCentavos },
                CandidataACastigo = d.CandidataACastigo,
            },
        };
    }

    /// <summary>Elabora el informe trimestral de calificación (<c>SCRUM-100 / CU-D7.3</c>).</summary>
    public override async Task<InformeCalificacionRespuesta> ElaborarInformeCalificacion(
        ElaborarInformeCalificacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId)
            || !IntentarParsearFecha(request.FechaCorte, out var fechaCorte))
        {
            return new() { Exito = false, Error = CrearError("E-COM-SOLICITUD", "Revise el identificador del comando y la fecha de corte.", false) };
        }

        var res = await servicioInforme
            .ElaborarInforme(
                new ElaborarInformeCalificacionComando(
                    comandoId,
                    fechaCorte,
                    request.GenerarAsientoAjuste,
                    string.IsNullOrWhiteSpace(request.GlosaAjuste) ? null : request.GlosaAjuste),
                context.CancellationToken)
            .ConfigureAwait(false);

        return MapearRespuestaInforme(res, "No se pudo elaborar el informe de calificación.");
    }

    /// <summary>Aprueba el informe trimestral de calificación (<c>SCRUM-100 / CU-D7.3</c>).</summary>
    public override async Task<InformeCalificacionRespuesta> AprobarInformeCalificacion(
        AprobarInformeCalificacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId)
            || !IntentarParsearUuid(request.InformeCalificacionId, out var informeId)
            || !IntentarParsearUuid(request.FirmadoRepresentante, out var representanteId)
            || !IntentarParsearUuid(request.ResolucionDirectivoId, out var resolucionDirectivoId)
            || !IntentarParsearUuid(request.ResolucionControlId, out var resolucionControlId)
            || !IntentarParsearUuid(request.ArchivoId, out var archivoId)
            || !IntentarParsearUuidOpcional(request.AsientoId, out var asientoId))
        {
            return new() { Exito = false, Error = CrearError("E-COM-SOLICITUD", "Revise los identificadores UUID enviados para aprobar el informe.", false) };
        }

        var res = await servicioInforme
            .AprobarInforme(
                new AprobarInformeCalificacionComando(
                    comandoId,
                    informeId,
                    representanteId,
                    resolucionDirectivoId,
                    resolucionControlId,
                    archivoId,
                    request.Recomendaciones,
                    asientoId),
                context.CancellationToken)
            .ConfigureAwait(false);

        return MapearRespuestaInforme(res, "No se pudo aprobar el informe de calificación.");
    }

    /// <summary>Registra la presentación del informe ante la SEPS (<c>SCRUM-100 / CU-D7.3</c>).</summary>
    public override async Task<InformeCalificacionRespuesta> PresentarInformeCalificacion(
        PresentarInformeCalificacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId)
            || !IntentarParsearUuid(request.InformeCalificacionId, out var informeId)
            || !IntentarParsearFecha(request.FechaPresentacion, out var fechaPresentacion))
        {
            return new() { Exito = false, Error = CrearError("E-COM-SOLICITUD", "Revise los identificadores y la fecha de presentación.", false) };
        }

        var res = await servicioInforme
            .PresentarInforme(
                new PresentarInformeCalificacionComando(comandoId, informeId, fechaPresentacion),
                context.CancellationToken)
            .ConfigureAwait(false);

        return MapearRespuestaInforme(res, "No se pudo presentar el informe de calificación.");
    }

    /// <summary>Consulta en solo lectura un informe de calificación (<c>SCRUM-100 / CU-D7.3</c>).</summary>
    public override async Task<InformeCalificacionRespuesta> ConsultarInformeCalificacion(
        ConsultarInformeCalificacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.InformeCalificacionId, out var informeId))
        {
            return new() { Exito = false, Error = CrearError("E-COM-SOLICITUD", "El identificador del informe no tiene formato UUID válido.", false) };
        }

        var res = await servicioInforme
            .ConsultarInforme(informeId, context.CancellationToken)
            .ConfigureAwait(false);

        return MapearRespuestaInforme(res, "No se pudo consultar el informe de calificación.");
    }

    /// <summary>Castiga un crédito en categoría E con provisión total (<c>SCRUM-101 / CU-D7.4</c>).</summary>
    public override async Task<CastigarCreditoRespuesta> CastigarCredito(
        CastigarCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId)
            || !IntentarParsearUuid(request.CreditoId, out var creditoId)
            || !IntentarParsearUuid(request.ResolucionId, out var resolucionId)
            || !IntentarParsearUuidOpcional(request.SolicitudAprobacionId, out var solicitudAprobacionId)
            || !IntentarParsearUuidOpcional(request.AprobadoPor, out var aprobadoPor))
        {
            return new() { Exito = false, Error = CrearError("E-COM-SOLICITUD", "Revise los identificadores UUID enviados para el castigo.", false) };
        }

        var res = await servicioCastigo
            .Castigar(
                new CastigarCreditoComando(
                    comandoId,
                    creditoId,
                    resolucionId,
                    solicitudAprobacionId,
                    aprobadoPor,
                    request.PorIncobrabilidad,
                    string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte,
                    string.IsNullOrWhiteSpace(request.Glosa) ? null : request.Glosa),
                context.CancellationToken)
            .ConfigureAwait(false);

        if (res.EsFallo || res.Datos is null)
        {
            return new()
            {
                Exito = false,
                Error = CrearError(
                    res.Error?.Codigo ?? "E-CRE-CASTIGO",
                    res.Error?.Mensaje ?? "No se pudo castigar el crédito.",
                    res.Error?.EsTecnico ?? false),
            };
        }

        var d = res.Datos;
        return new CastigarCreditoRespuesta
        {
            Exito = true,
            Castigo = new CastigoCreditoContrato
            {
                CastigoId = d.CastigoId.ToString("D"),
                CreditoId = d.CreditoId.ToString("D"),
                NumeroOperacion = d.NumeroOperacion,
                Fecha = d.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Capital = new Dinero { Centavos = d.CapitalCentavos },
                InteresesRegularizados = new Dinero { Centavos = d.InteresesRegularizadosCentavos },
                ResolucionId = d.ResolucionId.ToString("D"),
                TransaccionId = d.TransaccionId.ToString("D"),
                Comprobante = d.Comprobante,
                AsientoId = d.AsientoId.ToString("D"),
                NumeroAsiento = d.NumeroAsiento,
                AsientoRegularizacionInteresesId = d.AsientoRegularizacionInteresesId?.ToString("D") ?? string.Empty,
                EstadoCreditoResultante = d.EstadoCreditoResultante,
            },
        };
    }

    private static InformeCalificacionRespuesta MapearRespuestaInforme(
        SICAFIN.Aplicacion.Comun.RespuestaAplicacion<InformeCalificacionDto> res,
        string mensajePorDefecto)
    {
        if (res.EsFallo || res.Datos is null)
        {
            return new()
            {
                Exito = false,
                Error = CrearError(
                    res.Error?.Codigo ?? "E-CRE-INFORME",
                    res.Error?.Mensaje ?? mensajePorDefecto,
                    res.Error?.EsTecnico ?? false),
            };
        }

        var d = res.Datos;
        var contrato = new InformeCalificacionContrato
        {
            InformeCalificacionId = d.InformeCalificacionId.ToString("D"),
            PeriodoContableId = d.PeriodoContableId.ToString("D"),
            FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ElaboradoPor = d.ElaboradoPor.ToString("D"),
            Estado = d.Estado,
            FirmadoRepresentante = d.FirmadoRepresentante?.ToString("D") ?? string.Empty,
            ResolucionDirectivoId = d.ResolucionDirectivoId?.ToString("D") ?? string.Empty,
            ResolucionControlId = d.ResolucionControlId?.ToString("D") ?? string.Empty,
            ArchivoId = d.ArchivoId?.ToString("D") ?? string.Empty,
            AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
            FechaPresentacion = d.FechaPresentacion?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            Recomendaciones = d.Recomendaciones ?? string.Empty,
            TotalAjusteRequerido = new Dinero { Centavos = d.TotalAjusteRequeridoCentavos },
        };

        foreach (var r in d.Renglones)
        {
            contrato.Renglones.Add(new LineaInformeCalificacionContrato
            {
                Renglon = r.Renglon,
                TipoActivo = r.TipoActivo,
                SegmentoId = r.SegmentoId?.ToString("D") ?? string.Empty,
                Categoria = r.Categoria ?? string.Empty,
                Agrupacion = r.Agrupacion,
                Saldo = new Dinero { Centavos = r.SaldoCentavos },
                ProvisionRequerida = new Dinero { Centavos = r.ProvisionRequeridaCentavos },
                ProvisionMinima = new Dinero { Centavos = r.ProvisionMinimaCentavos },
                ProvisionConstituida = new Dinero { Centavos = r.ProvisionConstituidaCentavos },
                AjusteRequerido = new Dinero { Centavos = r.AjusteRequeridoCentavos },
                Diferencia = new Dinero { Centavos = r.DiferenciaCentavos },
            });
        }

        return new InformeCalificacionRespuesta { Exito = true, Informe = contrato };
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
}
