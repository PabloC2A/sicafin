using System.Globalization;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Contratos.Comun;
using ErrorContrato = SICAFIN.Contratos.Comun.Error;
using TipoErrorContrato = SICAFIN.Contratos.Comun.TipoError;

namespace SICAFIN.Servicio.Modulos.Comun;

/// <summary>
/// Implementación gRPC de <see cref="ServicioReportes"/> para vista previa tabular y exportación
/// documental por server-streaming en fragmentos de 64 KB (<c>SCRUM-147</c>).
/// </summary>
public sealed class ReportesGrpc(
    PresentarReporte presentar,
    TimeProvider? reloj = null) : ServicioReportes.ServicioReportesBase
{
    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;
    /// <summary>Tamaño fijo de cada fragmento emitido en <see cref="ExportarReporte"/> (64 KB).</summary>
    public const int TamanoFragmentoBytes = 65536;

    /// <inheritdoc />
    public override async Task<ConsultaReporteContableRespuesta> ConsultarReporteContable(
        ConsultaReporteContableSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var solicitud = ParsearSolicitud(request);
        if (solicitud.EsFallo)
        {
            return new ConsultaReporteContableRespuesta
            {
                Error = MapearError(solicitud.Error),
            };
        }

        var respuestaApp = await presentar.ConsultarParaServicio(solicitud.Datos!, context.CancellationToken).ConfigureAwait(false);
        if (respuestaApp.EsFallo)
        {
            return new ConsultaReporteContableRespuesta
            {
                Error = MapearError(respuestaApp.Error),
            };
        }

        return ConstruirRespuestaTabular(respuestaApp.Datos!);
    }

    /// <inheritdoc />
    public override async Task ExportarReporte(
        ExportarReporteSolicitud request,
        IServerStreamWriter<FragmentoArchivoReporte> responseStream,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(responseStream);
        ArgumentNullException.ThrowIfNull(context);

        var formato = MapearFormato(request.Formato);
        if (formato is null)
        {
            await EnviarFragmentoError(
                responseStream,
                ErrorAplicacion.Funcional("E-REP-FORMATO", "Seleccione un formato de exportación válido (PDF o Excel)."),
                context).ConfigureAwait(false);
            return;
        }

        if (request.Consulta is null)
        {
            await EnviarFragmentoError(
                responseStream,
                ErrorAplicacion.Funcional("E-REP-CONSULTA", "Especifique los parámetros de consulta del reporte a exportar."),
                context).ConfigureAwait(false);
            return;
        }

        var solicitud = ParsearSolicitud(request.Consulta);
        if (solicitud.EsFallo)
        {
            await EnviarFragmentoError(responseStream, solicitud.Error, context).ConfigureAwait(false);
            return;
        }

        using var flujo = new MemoryStream();
        var exportacion = await presentar.ExportarEnFlujoParaServicio(
            solicitud.Datos!,
            formato.Value,
            flujo,
            context.CancellationToken).ConfigureAwait(false);

        if (exportacion.EsFallo)
        {
            await EnviarFragmentoError(responseStream, exportacion.Error, context).ConfigureAwait(false);
            return;
        }

        var metadatos = exportacion.Datos!;
        flujo.Position = 0;

        var buffer = new byte[TamanoFragmentoBytes];
        var indice = 0;

        while (true)
        {
            var leidos = await flujo.ReadAsync(buffer.AsMemory(0, buffer.Length), context.CancellationToken).ConfigureAwait(false);
            if (leidos == 0 && indice > 0)
            {
                break;
            }

            var esUltimo = flujo.Position >= flujo.Length || leidos == 0;
            var fragmento = new FragmentoArchivoReporte
            {
                NombreArchivo = metadatos.NombreArchivo,
                TipoContenido = metadatos.TipoContenido,
                HuellaSha256 = metadatos.HuellaSha256,
                Indice = indice,
                EsUltimo = esUltimo,
                Datos = ByteString.CopyFrom(buffer, 0, leidos),
            };

            context.CancellationToken.ThrowIfCancellationRequested();
            await responseStream.WriteAsync(fragmento).ConfigureAwait(false);
            indice++;

            if (esUltimo)
            {
                break;
            }
        }
    }

    private RespuestaAplicacion<SolicitudReporteContable> ParsearSolicitud(
        ConsultaReporteContableSolicitud request)
    {
        var tipo = MapearTipoReporte(request.Tipo);
        if (tipo is null)
        {
            return RespuestaAplicacion.Fallo<SolicitudReporteContable>(
                "E-REP-TIPO",
                "Seleccione un tipo de reporte contable válido.");
        }

        DateOnly fechaCorte;
        if (string.IsNullOrWhiteSpace(request.FechaCorte))
        {
            if (tipo != TipoReporteContable.PlanDeCuentas)
            {
                return RespuestaAplicacion.Fallo<SolicitudReporteContable>(
                    "E-REP-FECHA-CORTE",
                    "Indique la fecha de corte en formato yyyy-MM-dd.");
            }

            fechaCorte = DateOnly.FromDateTime(_reloj.GetUtcNow().UtcDateTime);
        }
        else if (!DateOnly.TryParseExact(
            request.FechaCorte.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out fechaCorte))
        {
            return RespuestaAplicacion.Fallo<SolicitudReporteContable>(
                "E-REP-FECHA-CORTE",
                "La fecha de corte debe usar el formato yyyy-MM-dd.");
        }

        DateOnly? fechaDesde = null;
        if (!string.IsNullOrWhiteSpace(request.FechaDesde))
        {
            if (!DateOnly.TryParseExact(
                request.FechaDesde.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var desdeParsed))
            {
                return RespuestaAplicacion.Fallo<SolicitudReporteContable>(
                    "E-REP-FECHA-DESDE",
                    "La fecha inicial debe usar el formato yyyy-MM-dd.");
            }

            fechaDesde = desdeParsed;
        }

        Guid? cuentaId = null;
        if (!string.IsNullOrWhiteSpace(request.CuentaContableId))
        {
            if (!Guid.TryParseExact(request.CuentaContableId.Trim(), "D", out var cuentaParsed) || cuentaParsed == Guid.Empty)
            {
                return RespuestaAplicacion.Fallo<SolicitudReporteContable>(
                    "E-REP-CUENTA",
                    "El identificador de la cuenta contable debe ser un UUID válido.");
            }

            cuentaId = cuentaParsed;
        }

        int? nivel = request.HasNivel ? request.Nivel : null;
        return RespuestaAplicacion.Exito(
            new SolicitudReporteContable(tipo.Value, fechaCorte, fechaDesde, nivel, cuentaId));
    }

    private static ConsultaReporteContableRespuesta ConstruirRespuestaTabular(TablaReporte tabla)
    {
        var respuesta = new ConsultaReporteContableRespuesta
        {
            Titulo = tabla.Titulo,
            FechaCorte = tabla.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            EsPreliminar = tabla.EsPreliminar,
        };

        foreach (var columna in tabla.Columnas)
        {
            respuesta.Columnas.Add(new ColumnaReporteProto
            {
                Nombre = columna.Nombre,
                Etiqueta = columna.Etiqueta,
            });
        }

        foreach (var fila in tabla.Filas)
        {
            var filaProto = new FilaReporteProto();
            foreach (var columna in tabla.Columnas)
            {
                fila.TryGetValue(columna.Nombre, out var valor);
                filaProto.Celdas.Add(new CeldaReporteProto
                {
                    Columna = columna.Nombre,
                    Valor = PresentarReporte.FormatearCeldaTexto(valor),
                });
            }

            respuesta.Filas.Add(filaProto);
        }

        return respuesta;
    }

    private static async Task EnviarFragmentoError(
        IServerStreamWriter<FragmentoArchivoReporte> responseStream,
        ErrorAplicacion error,
        ServerCallContext context)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        await responseStream.WriteAsync(
            new FragmentoArchivoReporte
            {
                Indice = 0,
                EsUltimo = true,
                Error = MapearError(error),
            }).ConfigureAwait(false);
    }

    private static TipoReporteContable? MapearTipoReporte(TipoReporteContableProto tipo) => tipo switch
    {
        TipoReporteContableProto.BalanceGeneral => TipoReporteContable.BalanceGeneral,
        TipoReporteContableProto.EstadoResultados => TipoReporteContable.EstadoResultados,
        TipoReporteContableProto.BalanceComprobacion => TipoReporteContable.BalanceComprobacion,
        TipoReporteContableProto.MayorGeneral => TipoReporteContable.MayorGeneral,
        TipoReporteContableProto.DiarioGeneral => TipoReporteContable.DiarioGeneral,
        TipoReporteContableProto.FlujoEfectivo => TipoReporteContable.FlujoEfectivo,
        TipoReporteContableProto.PlanDeCuentas => TipoReporteContable.PlanDeCuentas,
        _ => null,
    };

    private static FormatoSalida? MapearFormato(FormatoSalidaProto formato) => formato switch
    {
        FormatoSalidaProto.Pdf => FormatoSalida.Pdf,
        FormatoSalidaProto.Excel => FormatoSalida.Excel,
        _ => null,
    };

    private static ErrorContrato MapearError(ErrorAplicacion error) => new()
    {
        Codigo = error.Codigo,
        Mensaje = error.Mensaje,
        Tipo = error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
    };
}
