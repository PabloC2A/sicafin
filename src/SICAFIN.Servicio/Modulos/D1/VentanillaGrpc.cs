using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D1;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D1;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D1;

/// <summary>Adaptador gRPC de los casos de uso de ventanilla (<c>SCRUM-45</c>, <c>SCRUM-48</c>).</summary>
public sealed class VentanillaGrpc(
    ServicioAbrirTurno servicio,
    ServicioCerrarTurnoConArqueo? cierreTurno = null) : ServicioVentanilla.ServicioVentanillaBase
{
    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<AbrirTurnoRespuesta> AbrirTurno(
        AbrirTurnoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return Rechazar("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (!Guid.TryParseExact(request.CajaId, "D", out var cajaId) || cajaId == Guid.Empty)
        {
            return Rechazar("E-TES-TURNO-CAJA-NO-ENCONTRADA", "El identificador de la caja no tiene formato UUID válido.");
        }

        if (request.SaldoInicial is not { } saldoInicial)
        {
            return Rechazar("E-TES-TURNO-SALDO-INVALIDO", "Declare el saldo inicial de la caja, incluso si es cero.");
        }

        var resultado = await servicio.AbrirTurno(
            new AbrirTurnoComando(comandoId, cajaId, saldoInicial.Centavos), context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return Rechazar(resultado.Error.Codigo, resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var turno = resultado.Datos!;
        return new AbrirTurnoRespuesta
        {
            Exito = true,
            TurnoId = turno.TurnoId.ToString("D"),
            CajaId = turno.CajaId.ToString("D"),
            CajeroId = turno.CajeroId.ToString("D"),
            Fecha = turno.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            SaldoInicial = new Dinero { Centavos = turno.SaldoInicialCentavos },
            SaldoSistema = new Dinero { Centavos = turno.SaldoSistemaCentavos },
            Estado = turno.Estado,
        };
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ArquearTurnoRespuesta> ArquearTurno(
        ArquearTurnoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cierreTurno is null)
        {
            return RechazarArqueo("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de cierre de turno con arqueo no está configurado.", TipoError.Tecnico);
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Guid.TryParseExact(request.TurnoId, "D", out var parsedTurnoId) || parsedTurnoId == Guid.Empty)
            {
                return RechazarArqueo("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene formato UUID válido.");
            }

            turnoId = parsedTurnoId;
        }

        if (!TryMapearDetalles(request.Detalles, out var detalles))
        {
            return RechazarArqueo("E-TES-ARQUEO-DENOMINACION-INVALIDA", "Cada renglón del conteo debe incluir una denominación monetaria.");
        }

        var resultado = await cierreTurno.Arquear(
            new ArquearTurnoConsulta(turnoId, detalles),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarArqueo(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        var respuesta = new ArquearTurnoRespuesta
        {
            Exito = true,
            TurnoId = datos.TurnoId.ToString("D"),
            CajaId = datos.CajaId.ToString("D"),
            CajeroId = datos.CajeroId.ToString("D"),
            Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TotalSistema = new Dinero { Centavos = datos.TotalSistemaCentavos },
            TotalFisico = new Dinero { Centavos = datos.TotalFisicoCentavos },
            Diferencia = new Dinero { Centavos = datos.DiferenciaCentavos },
            Resultado = datos.Resultado,
            ExigeTestigo = datos.ExigeTestigo,
            RequiereJustificacion = datos.RequiereJustificacion,
        };

        foreach (var d in datos.Detalles)
        {
            respuesta.Detalles.Add(new DetalleConteoContrato
            {
                Denominacion = new Dinero { Centavos = d.DenominacionCentavos },
                Cantidad = d.Cantidad,
            });
        }

        return respuesta;
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CerrarTurnoConArqueoRespuesta> CerrarTurnoConArqueo(
        CerrarTurnoConArqueoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cierreTurno is null)
        {
            return RechazarCierre("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de cierre de turno con arqueo no está configurado.", TipoError.Tecnico);
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return RechazarCierre("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Guid.TryParseExact(request.TurnoId, "D", out var parsedTurnoId) || parsedTurnoId == Guid.Empty)
            {
                return RechazarCierre("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene formato UUID válido.");
            }

            turnoId = parsedTurnoId;
        }

        Guid? testigoId = null;
        if (!string.IsNullOrWhiteSpace(request.TestigoId))
        {
            if (!Guid.TryParseExact(request.TestigoId, "D", out var parsedTestigoId) || parsedTestigoId == Guid.Empty)
            {
                return RechazarCierre("E-TES-007", "El identificador del testigo no tiene formato UUID válido.");
            }

            testigoId = parsedTestigoId;
        }

        if (!TryMapearDetalles(request.Detalles, out var detalles))
        {
            return RechazarCierre("E-TES-ARQUEO-DENOMINACION-INVALIDA", "Cada renglón del conteo debe incluir una denominación monetaria.");
        }

        ActaArqueoEntrada? acta = null;
        if (request.Acta is { } actaContrato)
        {
            if (!Guid.TryParseExact(actaContrato.PoliticaRetencionId, "D", out var politicaId) || politicaId == Guid.Empty)
            {
                return RechazarCierre("E-CMP-POLITICA-RETENCION", "La política de retención documental no tiene formato UUID válido.");
            }

            DateOnly? conservarHasta = null;
            if (!string.IsNullOrWhiteSpace(actaContrato.ConservarHasta))
            {
                if (!DateOnly.TryParseExact(actaContrato.ConservarHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaConservacion))
                {
                    return RechazarCierre("E-CMP-FECHA-CONSERVACION", "La fecha de conservación del acta debe tener formato AAAA-MM-DD.");
                }

                conservarHasta = fechaConservacion;
            }

            acta = new ActaArqueoEntrada(
                actaContrato.NombreArchivo,
                actaContrato.Clasificacion,
                actaContrato.Contenido.Memory,
                politicaId,
                string.IsNullOrWhiteSpace(actaContrato.HuellaSha256Esperada) ? null : actaContrato.HuellaSha256Esperada,
                actaContrato.HasTamanoBytesDeclarado ? actaContrato.TamanoBytesDeclarado : null,
                conservarHasta);
        }

        var resultado = await cierreTurno.CerrarArqueo(
            new CerrarTurnoConArqueoComando(
                comandoId,
                turnoId,
                detalles,
                testigoId,
                string.IsNullOrWhiteSpace(request.Justificacion) ? null : request.Justificacion,
                acta),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarCierre(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        var respuesta = new CerrarTurnoConArqueoRespuesta
        {
            Exito = true,
            TurnoId = datos.TurnoId.ToString("D"),
            CajaId = datos.CajaId.ToString("D"),
            CajeroId = datos.CajeroId.ToString("D"),
            Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            EstadoTurno = datos.EstadoTurno,
            ArqueoId = datos.ArqueoId.ToString("D"),
            TipoArqueo = datos.TipoArqueo,
            FechaHoraUtc = datos.FechaHoraUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            TotalSistema = new Dinero { Centavos = datos.TotalSistemaCentavos },
            TotalFisico = new Dinero { Centavos = datos.TotalFisicoCentavos },
            Diferencia = new Dinero { Centavos = datos.DiferenciaCentavos },
            Resultado = datos.Resultado,
            RealizadoPor = datos.RealizadoPor.ToString("D"),
            TestigoId = datos.TestigoId?.ToString("D") ?? string.Empty,
            ArchivoId = datos.ArchivoId.ToString("D"),
            HuellaActaSha256 = datos.HuellaActaSha256,
            TamanoActaBytes = datos.TamanoActaBytes,
            Justificacion = datos.Justificacion ?? string.Empty,
            ExcepcionSinTestigoRegistrada = datos.ExcepcionSinTestigoRegistrada,
            PendienteRegularizar = datos.PendienteRegularizar,
        };

        foreach (var d in datos.Detalles)
        {
            respuesta.Detalles.Add(new DetalleConteoContrato
            {
                Denominacion = new Dinero { Centavos = d.DenominacionCentavos },
                Cantidad = d.Cantidad,
            });
        }

        return respuesta;
    }

    private static bool TryMapearDetalles(
        Google.Protobuf.Collections.RepeatedField<DetalleConteoContrato> origen,
        out List<DetalleConteoEntrada> destino)
    {
        destino = new List<DetalleConteoEntrada>(origen.Count);
        foreach (var d in origen)
        {
            if (d.Denominacion is null)
            {
                return false;
            }

            destino.Add(new DetalleConteoEntrada(d.Denominacion.Centavos, d.Cantidad));
        }

        return true;
    }

    private static AbrirTurnoRespuesta Rechazar(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static ArquearTurnoRespuesta RechazarArqueo(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static CerrarTurnoConArqueoRespuesta RechazarCierre(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };
}
