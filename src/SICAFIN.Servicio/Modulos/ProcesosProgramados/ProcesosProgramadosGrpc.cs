using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ProcesosProgramados;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.ProcesosProgramados;

/// <summary>Adaptador gRPC de <c>D15 Procesos programados</c>.</summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class ProcesosProgramadosGrpc(
    ServicioSellarBitacora servicio,
    ServicioMarcarCuentasInactivas? marcarInactivas = null,
    ServicioReclasificarGrupoDeLaCaja? reclasificarGrupo = null,
    ServicioEvaluarReglasDeCumplimiento? evaluarReglas = null,
    ServicioDevengarInteresDiario? devengarInteres = null,
    ServicioCapitalizarIntereses? capitalizarIntereses = null,
    ServicioGenerarMoraYDebitarCuotasVencidas? generarMora = null)
    : ServicioProcesosProgramados.ServicioProcesosProgramadosBase
{
    /// <inheritdoc />
    public override async Task<SellarBitacoraRespuesta> SellarBitacora(
        SellarBitacoraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return RechazarSello("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (!IntentarParsearFechaOpcional(request.Fecha, out var fecha))
        {
            return RechazarSello("E-AUD-SELLO-FECHA", "La fecha del sello debe usar el formato AAAA-MM-DD.");
        }

        if (!IntentarParsearGuidOpcional(request.PoliticaRetencionId, out var politicaId))
        {
            return RechazarSello("E-CMP-POLITICA-RETENCION", "La política de retención indicada no tiene formato UUID válido.");
        }

        long? eventoDesde = request.HasEventoDesde ? request.EventoDesde : null;
        long? eventoHasta = request.HasEventoHasta ? request.EventoHasta : null;

        var respuesta = await servicio.SellarDia(
            new SellarBitacoraComando(comandoId, fecha, eventoDesde, eventoHasta, politicaId),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return RechazarSello(
                respuesta.Error.Codigo,
                respuesta.Error.Mensaje,
                respuesta.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var sello = respuesta.Datos!;
        return new SellarBitacoraRespuesta
        {
            Exito = true,
            Sello = new SelloBitacoraDatos
            {
                SelloId = sello.SelloId.ToString("D", CultureInfo.InvariantCulture),
                Fecha = sello.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EventoDesde = sello.EventoDesde,
                EventoHasta = sello.EventoHasta,
                CantidadEventos = sello.CantidadEventos,
                HashRaiz = sello.HashRaiz,
                ComprobanteArchivoId = sello.ComprobanteArchivoId.ToString("D", CultureInfo.InvariantCulture),
                ComprobanteNombre = sello.ComprobanteNombre,
                ComprobanteHuellaSha256 = sello.ComprobanteHuellaSha256,
                ComprobanteTamanoBytes = sello.ComprobanteTamanoBytes,
                EmitidoEnUtc = sello.EmitidoEnUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            },
        };
    }

    /// <inheritdoc />
    public override async Task<ConsultarSellosBitacoraRespuesta> ConsultarSellosBitacora(
        ConsultarSellosBitacoraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearFechaOpcional(request.Fecha, out var fecha))
        {
            return new ConsultarSellosBitacoraRespuesta
            {
                Exito = false,
                Error = CrearError("E-AUD-SELLO-FECHA", "La fecha del sello debe usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        var respuesta = await servicio.ConsultarSellos(fecha, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new ConsultarSellosBitacoraRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.Error.Codigo,
                    respuesta.Error.Mensaje,
                    respuesta.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional),
            };
        }

        var salida = new ConsultarSellosBitacoraRespuesta { Exito = true };
        foreach (var item in respuesta.Datos!)
        {
            var eventoHasta = item.EventoHasta ?? item.EventoDesde;
            var cantidad = eventoHasta >= item.EventoDesde
                ? (int)Math.Min(int.MaxValue, eventoHasta - item.EventoDesde + 1)
                : 0;

            salida.Sellos.Add(new SelloBitacoraDatos
            {
                SelloId = item.SelloId.ToString("D", CultureInfo.InvariantCulture),
                Fecha = item.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EventoDesde = item.EventoDesde,
                EventoHasta = eventoHasta,
                CantidadEventos = cantidad,
                HashRaiz = item.HashRaiz,
                ComprobanteArchivoId = item.ComprobanteArchivoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
                ComprobanteNombre = item.ComprobanteNombre ?? string.Empty,
                ComprobanteHuellaSha256 = item.ComprobanteHuellaSha256 ?? string.Empty,
                ComprobanteTamanoBytes = item.ComprobanteTamanoBytes ?? 0L,
                EmitidoEnUtc = item.EmitidoEnUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) ?? string.Empty,
            });
        }

        return salida;
    }

    /// <inheritdoc />
    public override async Task<MarcarCuentasInactivasRespuesta> MarcarCuentasInactivas(
        MarcarCuentasInactivasSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (marcarInactivas is null)
        {
            return new MarcarCuentasInactivasRespuesta
            {
                Exito = false,
                Error = CrearError("E-PROCESO-NO-REGISTRADO", "El servicio de cuentas inactivas no está registrado.", TipoError.Tecnico),
            };
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return new MarcarCuentasInactivasRespuesta
            {
                Exito = false,
                Error = CrearError("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearFechaOpcional(request.FechaCorte, out var fechaCorte))
        {
            return new MarcarCuentasInactivasRespuesta
            {
                Exito = false,
                Error = CrearError("E-REG-FECHA-CORTE", "La fecha de corte debe usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        var res = await marcarInactivas.MarcarInactivas(
            new MarcarCuentasInactivasComando(comandoId, fechaCorte),
            context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new MarcarCuentasInactivasRespuesta
            {
                Exito = false,
                Error = CrearError(res.Error.Codigo, res.Error.Mensaje, res.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional),
            };
        }

        var d = res.Datos!;
        var datos = new MarcarCuentasInactivasDatos
        {
            FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            MesesInactividadVigentes = d.MesesInactividadVigentes,
            CuentasEvaluadas = d.CuentasEvaluadas,
            CuentasInactivadas = d.CuentasInactivadas,
        };
        foreach (var id in d.CuentasInactivadasIds)
        {
            datos.CuentasInactivadasIds.Add(id.ToString("D", CultureInfo.InvariantCulture));
        }

        return new MarcarCuentasInactivasRespuesta { Exito = true, Resultado = datos };
    }

    /// <inheritdoc />
    public override async Task<ReclasificarGrupoDeLaCajaRespuesta> ReclasificarGrupoDeLaCaja(
        ReclasificarGrupoDeLaCajaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (reclasificarGrupo is null)
        {
            return new ReclasificarGrupoDeLaCajaRespuesta
            {
                Exito = false,
                Error = CrearError("E-PROCESO-NO-REGISTRADO", "El servicio de reclasificación de grupo no está registrado.", TipoError.Tecnico),
            };
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return new ReclasificarGrupoDeLaCajaRespuesta
            {
                Exito = false,
                Error = CrearError("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!DateOnly.TryParseExact(request.FechaCorte?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaCorte))
        {
            return new ReclasificarGrupoDeLaCajaRespuesta
            {
                Exito = false,
                Error = CrearError("E-REG-FECHA-CORTE", "La fecha de corte debe usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidOpcional(request.AsientoCierreId, out var asientoCierreId))
        {
            return new ReclasificarGrupoDeLaCajaRespuesta
            {
                Exito = false,
                Error = CrearError("E-CON-ASIENTO-ID", "El asiento de cierre no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        long? activos = request.HasActivosTotalesCentavos ? request.ActivosTotalesCentavos : null;
        var res = await reclasificarGrupo.Reclasificar(
            new ReclasificarGrupoDeLaCajaComando(
                comandoId,
                fechaCorte,
                activos,
                asientoCierreId,
                string.IsNullOrWhiteSpace(request.SegmentoSfps) ? null : request.SegmentoSfps),
            context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new ReclasificarGrupoDeLaCajaRespuesta
            {
                Exito = false,
                Error = CrearError(res.Error.Codigo, res.Error.Mensaje, res.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional),
            };
        }

        var d = res.Datos!;
        return new ReclasificarGrupoDeLaCajaRespuesta
        {
            Exito = true,
            Resultado = new ReclasificacionGrupoDatos
            {
                InstitucionId = d.InstitucionId.ToString("D", CultureInfo.InvariantCulture),
                FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                GrupoId = d.GrupoId.ToString("D", CultureInfo.InvariantCulture),
                CodigoGrupo = d.CodigoGrupo,
                ActivosTotalesCentavos = d.ActivosTotalesCentavos,
                TopeActivosVigenteCentavos = d.TopeActivosVigenteCentavos,
                SuperaTopeActivos = d.SuperaTopeActivos,
                AlertaId = d.AlertaId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
                MensajeAlerta = d.MensajeAlerta ?? string.Empty,
            },
        };
    }

    /// <inheritdoc />
    public override async Task<EvaluarReglasDeCumplimientoRespuesta> EvaluarReglasDeCumplimiento(
        EvaluarReglasDeCumplimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (evaluarReglas is null)
        {
            return new EvaluarReglasDeCumplimientoRespuesta
            {
                Exito = false,
                Error = CrearError("E-PROCESO-NO-REGISTRADO", "El servicio de evaluación de cumplimiento no está registrado.", TipoError.Tecnico),
            };
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return new EvaluarReglasDeCumplimientoRespuesta
            {
                Exito = false,
                Error = CrearError("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        if (!DateOnly.TryParseExact(request.FechaCorte?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaCorte))
        {
            return new EvaluarReglasDeCumplimientoRespuesta
            {
                Exito = false,
                Error = CrearError("E-REG-FECHA-CORTE", "La fecha de corte debe usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        if (!IntentarParsearGuidOpcional(request.ResponsableAlertaId, out var responsableId))
        {
            return new EvaluarReglasDeCumplimientoRespuesta
            {
                Exito = false,
                Error = CrearError("E-REG-RESPONSABLE-CUMPLIMIENTO", "El responsable indicado no tiene formato UUID válido.", TipoError.Funcional),
            };
        }

        var valores = request.ValoresMedidos.Count > 0
            ? new Dictionary<string, long>(request.ValoresMedidos, StringComparer.OrdinalIgnoreCase)
            : null;
        var res = await evaluarReglas.EvaluarReglas(
            new EvaluarReglasDeCumplimientoComando(
                comandoId,
                fechaCorte,
                string.IsNullOrWhiteSpace(request.Momento) ? null : request.Momento,
                responsableId,
                valores),
            context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new EvaluarReglasDeCumplimientoRespuesta
            {
                Exito = false,
                Error = CrearError(res.Error.Codigo, res.Error.Mensaje, res.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional),
            };
        }

        var d = res.Datos!;
        var datos = new EvaluarReglasDeCumplimientoDatos
        {
            FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ReglasEvaluadas = d.ReglasEvaluadas,
            ReglasCumplidas = d.ReglasCumplidas,
            ReglasIncumplidas = d.ReglasIncumplidas,
            AlertasGeneradas = d.AlertasGeneradas,
        };
        foreach (var item in d.Detalle)
        {
            datos.Detalle.Add(new EvaluacionReglaResultadoDatos
            {
                EvaluacionId = item.EvaluacionId.ToString("D", CultureInfo.InvariantCulture),
                ReglaId = item.ReglaId.ToString("D", CultureInfo.InvariantCulture),
                CodigoRegla = item.CodigoRegla,
                ValorMedido = item.ValorMedido,
                ValorLimite = item.ValorLimite,
                Resultado = item.Resultado,
                AlertaCumplimientoId = item.AlertaCumplimientoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            });
        }

        return new EvaluarReglasDeCumplimientoRespuesta { Exito = true, Resultado = datos };
    }

    /// <inheritdoc />
    public override async Task<DevengarInteresDiarioRespuesta> DevengarInteresDiario(
        DevengarInteresDiarioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (devengarInteres is null)
        {
            return new DevengarInteresDiarioRespuesta { Exito = false, Error = CrearError("E-PROCESO-NO-REGISTRADO", "Servicio no registrado.", TipoError.Tecnico) };
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return new DevengarInteresDiarioRespuesta { Exito = false, Error = CrearError("E-COM-COMANDO-ID", "Identificador de comando inválido.", TipoError.Funcional) };
        }

        if (!DateOnly.TryParseExact(request.Fecha?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            return new DevengarInteresDiarioRespuesta { Exito = false, Error = CrearError("E-AHO-DEVENGO-FECHA", "La fecha debe usar formato AAAA-MM-DD.", TipoError.Funcional) };
        }

        var res = await devengarInteres.DevengarDia(new DevengarInteresDiarioComando(comandoId, fecha), context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new DevengarInteresDiarioRespuesta { Exito = false, Error = CrearError(res.Error.Codigo, res.Error.Mensaje, res.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional) };
        }

        var d = res.Datos!;
        return new DevengarInteresDiarioRespuesta
        {
            Exito = true,
            Resultado = new DevengarInteresDiarioDatos
            {
                Fecha = d.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                BaseDiasAnio = d.BaseDiasAnio,
                CuentasEvaluadas = d.CuentasEvaluadas,
                DevengosRegistrados = d.DevengosRegistrados,
                DevengosOmitidosYaExistentes = d.DevengosOmitidosYaExistentes,
                TotalInteresMillonesimasCentavo = d.TotalInteresMillonesimasCentavo,
            },
        };
    }

    /// <inheritdoc />
    public override async Task<CapitalizarInteresesRespuesta> CapitalizarIntereses(
        CapitalizarInteresesSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (capitalizarIntereses is null)
        {
            return new CapitalizarInteresesRespuesta { Exito = false, Error = CrearError("E-PROCESO-NO-REGISTRADO", "Servicio no registrado.", TipoError.Tecnico) };
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return new CapitalizarInteresesRespuesta { Exito = false, Error = CrearError("E-COM-COMANDO-ID", "Identificador de comando inválido.", TipoError.Funcional) };
        }

        if (!DateOnly.TryParseExact(request.FechaCierreMes?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            return new CapitalizarInteresesRespuesta { Exito = false, Error = CrearError("E-AHO-CAPITALIZACION-FECHA", "La fecha debe usar formato AAAA-MM-DD.", TipoError.Funcional) };
        }

        var res = await capitalizarIntereses.CapitalizarMes(new CapitalizarInteresesComando(comandoId, fecha), context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new CapitalizarInteresesRespuesta { Exito = false, Error = CrearError(res.Error.Codigo, res.Error.Mensaje, res.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional) };
        }

        var d = res.Datos!;
        return new CapitalizarInteresesRespuesta
        {
            Exito = true,
            Resultado = new CapitalizarInteresesDatos
            {
                Periodo = d.Periodo,
                FechaCierreMes = d.FechaCierreMes.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                CuentasCapitalizadas = d.CuentasCapitalizadas,
                CuentasConError = d.CuentasConError,
                TotalInteresCapitalizadoCentavos = d.TotalInteresCapitalizadoCentavos,
                AlertasResuGeneradas = d.AlertasResuGeneradas,
            },
        };
    }

    /// <inheritdoc />
    public override async Task<GenerarMoraYDebitarCuotasRespuesta> GenerarMoraYDebitarCuotas(
        GenerarMoraYDebitarCuotasSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (generarMora is null)
        {
            return new GenerarMoraYDebitarCuotasRespuesta { Exito = false, Error = CrearError("E-PROCESO-NO-REGISTRADO", "Servicio no registrado.", TipoError.Tecnico) };
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return new GenerarMoraYDebitarCuotasRespuesta { Exito = false, Error = CrearError("E-COM-COMANDO-ID", "Identificador de comando inválido.", TipoError.Funcional) };
        }

        if (!DateOnly.TryParseExact(request.FechaCorte?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            return new GenerarMoraYDebitarCuotasRespuesta { Exito = false, Error = CrearError("E-CRE-MORA-FECHA", "La fecha debe usar formato AAAA-MM-DD.", TipoError.Funcional) };
        }

        HashSet<Guid>? autorizados = null;
        if (request.CreditosConDebitoAutorizado.Count > 0)
        {
            autorizados = [];
            foreach (var txt in request.CreditosConDebitoAutorizado)
            {
                if (Guid.TryParseExact(txt, "D", out var cid) && cid != Guid.Empty)
                {
                    autorizados.Add(cid);
                }
            }
        }

        var res = await generarMora.ProcesarVencidas(new GenerarMoraYDebitarCuotasComando(comandoId, fecha, autorizados), context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new GenerarMoraYDebitarCuotasRespuesta { Exito = false, Error = CrearError(res.Error.Codigo, res.Error.Mensaje, res.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional) };
        }

        var d = res.Datos!;
        return new GenerarMoraYDebitarCuotasRespuesta
        {
            Exito = true,
            Resultado = new GenerarMoraYDebitarCuotasDatos
            {
                FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                CuotasVencidasProcesadas = d.CuotasVencidasProcesadas,
                MoraGeneradaDeltaCentavos = d.MoraGeneradaDeltaCentavos,
                CuotasDebitadas = d.CuotasDebitadas,
                TotalDebitadoCentavos = d.TotalDebitadoCentavos,
                DebitosOmitidosPorSaldoInsuficiente = d.DebitosOmitidosPorSaldoInsuficiente,
            },
        };
    }

    private static bool IntentarParsearFechaOpcional(string? texto, out DateOnly? fecha)
    {
        fecha = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        if (!DateOnly.TryParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var valor))
        {
            return false;
        }

        fecha = valor;
        return true;
    }

    private static bool IntentarParsearGuidOpcional(string? texto, out Guid? id)
    {
        id = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        if (!Guid.TryParseExact(texto.Trim(), "D", out var valor) || valor == Guid.Empty)
        {
            return false;
        }

        id = valor;
        return true;
    }

    private static SellarBitacoraRespuesta RechazarSello(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, tipo),
        };

    private static Error CrearError(string codigo, string mensaje, TipoError tipo) =>
        new() { Codigo = codigo, Mensaje = mensaje, Tipo = tipo };
}
