using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Contratos.Aprobaciones;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Servicio.Modulos.Aprobaciones;

/// <summary>Adaptador de supervisión de caja y aprobaciones: valida identificadores y delega en la aplicación, sin lógica financiera.</summary>
public sealed class SupervisionDeCajaGrpc(
    ServicioAprobarOperacionConDobleFirma servicio,
    ServicioHacerArqueoSorpresivo servicioArqueoSorpresivo,
    ServicioRevertirTransaccion servicioRevertir,
    ServicioAnularDesembolso servicioAnularDesembolso)
    : ServicioSupervisionDeCaja.ServicioSupervisionDeCajaBase
{
    /// <inheritdoc />
    public override async Task<ConsultarSolicitudAprobacionRespuesta> ConsultarSolicitud(
        ConsultarSolicitudAprobacionSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (!Identificador(request.SolicitudId, out var id))
        {
            return new() { Error = ErrorEntrada() };
        }

        var respuesta = await servicio.ConsultarParaServicio(id, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.Datos is not { } s)
        {
            return new() { Error = MapearError(respuesta) };
        }

        return new()
        {
            Solicitud = new SolicitudAprobacionContrato
            {
                SolicitudId = s.SolicitudId.ToString("D"),
                Operacion = s.Operacion,
                SolicitanteId = s.SolicitanteId.ToString("D"),
                Solicitante = s.Solicitante,
                AprobadorId = s.AprobadorId?.ToString("D") ?? string.Empty,
                Estado = s.Estado,
                MontoCentavos = s.MontoCentavos,
                FechaSolicitudUtc = Fecha(s.FechaSolicitud),
                FechaResolucionUtc = s.FechaResolucion is { } fecha ? Fecha(fecha) : string.Empty,
                MotivoRechazo = s.MotivoRechazo ?? string.Empty,
            },
        };
    }

    /// <inheritdoc />
    public override async Task<ResolverSolicitudAprobacionRespuesta> ResolverSolicitud(
        ResolverSolicitudAprobacionSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (!Identificador(request.SolicitudId, out var id) || !Identificador(request.ComandoId?.Valor, out var comandoId))
        {
            return new() { Error = ErrorEntrada() };
        }

        if (!request.HasAprobar)
        {
            return new() { Error = new Error { Codigo = "E-AUD-DECISION", Mensaje = "Indique si aprueba o rechaza la solicitud.", Tipo = TipoError.Funcional } };
        }

        var respuesta = await servicio.ResolverParaServicio(
            new ResolverSolicitudComando(comandoId, id, request.Aprobar, request.MotivoRechazo), context.CancellationToken).ConfigureAwait(false);
        if (respuesta.Datos is not { } s)
        {
            return new() { Error = MapearError(respuesta) };
        }

        return new()
        {
            SolicitudId = s.SolicitudId.ToString("D"),
            Estado = s.Estado,
            ResueltaPor = s.ResueltaPor.ToString("D"),
            FechaResolucionUtc = Fecha(s.FechaResolucionUtc),
            MotivoRechazo = s.MotivoRechazo ?? string.Empty,
        };
    }

    /// <inheritdoc />
    public override async Task<ArquearSorpresivoRespuesta> ArquearSorpresivo(
        ArquearSorpresivoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        Guid? cajaId = null;
        if (!string.IsNullOrWhiteSpace(request.CajaId))
        {
            if (!Identificador(request.CajaId, out var c))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            cajaId = c;
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Identificador(request.TurnoId, out var t))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            turnoId = t;
        }

        var detalles = request.Detalles
            .Select(d => new DetalleConteoEntrada(d.Denominacion?.Centavos ?? 0, d.Cantidad))
            .ToArray();

        var res = await servicioArqueoSorpresivo
            .ArquearSorpresivo(new ArquearSorpresivoConsulta(cajaId, turnoId, detalles), context.CancellationToken)
            .ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new() { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        var d = res.Datos!;
        var resp = new ArquearSorpresivoRespuesta
        {
            Exito = true,
            TurnoId = d.TurnoId.ToString("D"),
            CajaId = d.CajaId.ToString("D"),
            CajeroId = d.CajeroId.ToString("D"),
            Fecha = d.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TotalSistema = new Dinero { Centavos = d.TotalSistemaCentavos },
            TotalFisico = new Dinero { Centavos = d.TotalFisicoCentavos },
            Diferencia = new Dinero { Centavos = d.DiferenciaCentavos },
            Resultado = d.Resultado,
            RequiereJustificacion = d.RequiereJustificacion,
        };
        resp.Detalles.AddRange(d.Detalles.Select(x => new DetalleConteoSorpresivoContrato
        {
            Denominacion = new Dinero { Centavos = x.DenominacionCentavos },
            Cantidad = x.Cantidad,
        }));
        return resp;
    }

    /// <inheritdoc />
    public override async Task<CerrarArqueoSorpresivoRespuesta> CerrarArqueoSorpresivo(
        CerrarArqueoSorpresivoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId))
        {
            return new() { Exito = false, Error = ErrorEntrada() };
        }

        Guid? cajaId = null;
        if (!string.IsNullOrWhiteSpace(request.CajaId))
        {
            if (!Identificador(request.CajaId, out var c))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            cajaId = c;
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Identificador(request.TurnoId, out var t))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            turnoId = t;
        }

        Guid? testigoId = null;
        if (!string.IsNullOrWhiteSpace(request.TestigoId))
        {
            if (!Identificador(request.TestigoId, out var tw))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            testigoId = tw;
        }

        ActaArqueoEntrada? acta = null;
        if (request.Acta is { } a)
        {
            if (!Identificador(a.PoliticaRetencionId, out var polId))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            DateOnly? conservarHasta = null;
            if (!string.IsNullOrWhiteSpace(a.ConservarHasta))
            {
                if (!DateOnly.TryParseExact(a.ConservarHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f))
                {
                    return new() { Exito = false, Error = new Error { Codigo = "E-COM-FECHA", Mensaje = "La fecha de conservación del acta no tiene formato AAAA-MM-DD.", Tipo = TipoError.Funcional } };
                }

                conservarHasta = f;
            }

            acta = new ActaArqueoEntrada(
                a.NombreArchivo,
                a.Clasificacion,
                a.Contenido.ToByteArray(),
                polId,
                string.IsNullOrWhiteSpace(a.HuellaSha256Esperada) ? null : a.HuellaSha256Esperada,
                a.TamanoBytesDeclarado > 0 ? a.TamanoBytesDeclarado : null,
                conservarHasta);
        }

        var detalles = request.Detalles
            .Select(d => new DetalleConteoEntrada(d.Denominacion?.Centavos ?? 0, d.Cantidad))
            .ToArray();

        var res = await servicioArqueoSorpresivo
            .CerrarArqueo(
                new CerrarArqueoSorpresivoComando(
                    comandoId,
                    cajaId,
                    turnoId,
                    detalles,
                    testigoId,
                    string.IsNullOrWhiteSpace(request.Justificacion) ? null : request.Justificacion,
                    acta),
                context.CancellationToken)
            .ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new() { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        var d = res.Datos!;
        var resp = new CerrarArqueoSorpresivoRespuesta
        {
            Exito = true,
            ArqueoId = d.ArqueoId.ToString("D"),
            TurnoId = d.TurnoId.ToString("D"),
            CajaId = d.CajaId.ToString("D"),
            CajeroId = d.CajeroId.ToString("D"),
            EstadoTurno = d.EstadoTurno,
            TipoArqueo = d.TipoArqueo,
            FechaHoraUtc = Fecha(d.FechaHoraUtc),
            TotalSistema = new Dinero { Centavos = d.TotalSistemaCentavos },
            TotalFisico = new Dinero { Centavos = d.TotalFisicoCentavos },
            Diferencia = new Dinero { Centavos = d.DiferenciaCentavos },
            Resultado = d.Resultado,
            RealizadoPor = d.RealizadoPor.ToString("D"),
            TestigoId = d.TestigoId.ToString("D"),
            ArchivoId = d.ArchivoId.ToString("D"),
            HuellaActaSha256 = d.HuellaActaSha256,
            TamanoActaBytes = d.TamanoActaBytes,
            Justificacion = d.Justificacion ?? string.Empty,
        };
        resp.Detalles.AddRange(d.Detalles.Select(x => new DetalleConteoSorpresivoContrato
        {
            Denominacion = new Dinero { Centavos = x.DenominacionCentavos },
            Cantidad = x.Cantidad,
        }));
        return resp;
    }

    /// <inheritdoc />
    public override async Task<RevertirTransaccionRespuesta> RevertirTransaccion(
        RevertirTransaccionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.TransaccionOriginalId, out var transaccionOriginalId))
        {
            return new() { Exito = false, Error = ErrorEntrada() };
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Identificador(request.TurnoId, out var t))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            turnoId = t;
        }

        Guid? solicitudAprobacionId = null;
        if (!string.IsNullOrWhiteSpace(request.SolicitudAprobacionId))
        {
            if (!Identificador(request.SolicitudAprobacionId, out var sa))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            solicitudAprobacionId = sa;
        }

        Guid? cargoSocioId = null;
        if (!string.IsNullOrWhiteSpace(request.CargoSocioId))
        {
            if (!Identificador(request.CargoSocioId, out var cs))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            cargoSocioId = cs;
        }

        var res = await servicioRevertir
            .Revertir(
                new RevertirTransaccionComando(
                    comandoId,
                    transaccionOriginalId,
                    request.Motivo,
                    turnoId,
                    solicitudAprobacionId,
                    cargoSocioId),
                context.CancellationToken)
            .ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new() { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        var d = res.Datos!;
        return new()
        {
            Exito = true,
            TransaccionOriginalId = d.TransaccionOriginalId.ToString("D"),
            TransaccionReversoId = d.TransaccionReversoId.ToString("D"),
            ComprobanteReverso = d.ComprobanteReverso,
            AsientoReversoId = d.AsientoReversoId.ToString("D"),
            NumeroAsientoReverso = d.NumeroAsientoReverso,
            CodigoTipo = d.CodigoTipo,
            Valor = new Dinero { Centavos = d.ValorCentavos },
            FechaContable = d.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TipoCompensacion = d.TipoCompensacion,
            MovimientosAhorroCompensados = d.MovimientosAhorroCompensados,
            CuotasRestauradas = d.CuotasRestauradas,
            CreditoRestauradoId = d.CreditoRestauradoId?.ToString("D") ?? string.Empty,
            EstadoCreditoResultante = d.EstadoCreditoResultante ?? string.Empty,
            CargoRestauradoId = d.CargoRestauradoId?.ToString("D") ?? string.Empty,
            TurnoId = d.TurnoId?.ToString("D") ?? string.Empty,
            AprobadoPor = d.AprobadoPor?.ToString("D") ?? string.Empty,
            SolicitudAprobacionId = d.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
        };
    }

    /// <inheritdoc />
    public override async Task<AnularDesembolsoRespuesta> AnularDesembolso(
        AnularDesembolsoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.CreditoId, out var creditoId))
        {
            return new() { Exito = false, Error = ErrorEntrada() };
        }

        Guid? solicitudAprobacionId = null;
        if (!string.IsNullOrWhiteSpace(request.SolicitudAprobacionId))
        {
            if (!Identificador(request.SolicitudAprobacionId, out var sa))
            {
                return new() { Exito = false, Error = ErrorEntrada() };
            }

            solicitudAprobacionId = sa;
        }

        var res = await servicioAnularDesembolso
            .AnularDesembolso(
                new AnularDesembolsoComando(
                    comandoId,
                    creditoId,
                    request.Motivo,
                    solicitudAprobacionId),
                context.CancellationToken)
            .ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new() { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        var d = res.Datos!;
        return new()
        {
            Exito = true,
            CreditoId = d.CreditoId.ToString("D"),
            DesembolsoId = d.DesembolsoId.ToString("D"),
            NumeroOperacion = d.NumeroOperacion,
            TransaccionAnulacionId = d.TransaccionAnulacionId.ToString("D"),
            ComprobanteAnulacion = d.ComprobanteAnulacion,
            AsientoId = d.AsientoId.ToString("D"),
            NumeroAsiento = d.NumeroAsiento,
            CuentaAhorroId = d.CuentaAhorroId.ToString("D"),
            MovimientoDebitoId = d.MovimientoDebitoId.ToString("D"),
            ValorNetoDebitado = new Dinero { Centavos = d.ValorNetoDebitadoCentavos },
            SaldoContableResultante = new Dinero { Centavos = d.SaldoContableResultanteCentavos },
            BloqueosLiberados = d.BloqueosLiberados,
            MontoBloqueosLiberados = new Dinero { Centavos = d.MontoBloqueosLiberadosCentavos },
            EstadoCreditoResultante = d.EstadoCreditoResultante,
            FechaContable = d.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            AprobadoPor = d.AprobadoPor?.ToString("D") ?? string.Empty,
            SolicitudAprobacionId = d.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
        };
    }

    private static Error MapearErrorAplicacion<T>(RespuestaAplicacion<T> respuesta) => new()
    {
        Codigo = respuesta.Error?.Codigo ?? "E-TES-ARQUEO",
        Mensaje = respuesta.Error?.Mensaje ?? "No se pudo completar el arqueo sorpresivo.",
        Tipo = respuesta.Error?.EsTecnico == true ? TipoError.Tecnico : TipoError.Funcional,
    };

    private static bool Identificador(string? valor, out Guid id) =>
        Guid.TryParseExact(valor, "D", out id) && id != Guid.Empty && valor == id.ToString("D");

    private static string Fecha(DateTimeOffset fecha) => fecha.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);

    private static Error ErrorEntrada() => new()
    {
        Codigo = "E-COM-COMANDO-ID",
        Mensaje = "Indique identificadores UUID válidos en minúsculas.",
        Tipo = TipoError.Funcional,
    };

    private static Error MapearError<T>(RespuestaSolicitud<T> respuesta) => new()
    {
        Codigo = respuesta.CodigoError ?? "E-AUD-SOLICITUD",
        Mensaje = respuesta.MensajeError ?? "No se puede procesar la solicitud.",
        Tipo = respuesta.EsErrorTecnico ? TipoError.Tecnico : TipoError.Funcional,
    };
}
