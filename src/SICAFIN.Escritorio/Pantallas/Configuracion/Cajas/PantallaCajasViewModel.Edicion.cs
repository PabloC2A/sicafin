using System.Text.Json;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaCajasViewModel
{
    private static readonly JsonSerializerOptions OpcionesEdicion = new(JsonSerializerDefaults.Web);

    private Task GuardarEdicionAsync(FilaCaja fila, OficinaDatosContrato oficina, TipoCajaContrato tipo, long centavos, CancellationToken ct)
    {
        var tipoTexto = tipo switch
        {
            TipoCajaContrato.TipoCajaVentanilla => "VENTANILLA",
            TipoCajaContrato.TipoCajaFondo => "FONDO",
            _ => string.Empty,
        };
        if (!_cajas.Contains(fila) || fila.OficinaId != oficina.OficinaId || !fila.PuedeEditarCaja || tipoTexto.Length == 0)
        {
            return Task.CompletedTask;
        }

        var captura = new DatosCaja(fila.CajaId, oficina.OficinaId, tipoTexto, centavos);
        return EjecutarEscrituraPersonalizadaAsync(OperacionRegistrarCaja, CrearEnvioEdicion(captura, tipo),
            (id, _, token) => RecuperarEdicionAsync(captura, id, token),
            (resultado, token) => ProcesarEdicionAsync(resultado, oficina, tipo, token), ct);
    }

    private Func<Guid, CancellationToken, Task<RespuestaEdicion>> CrearEnvioEdicion(DatosCaja captura, TipoCajaContrato tipo)
    {
        var cliente = Canal.ClienteConSesionFijada<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
        return async (id, ct) =>
        {
            var solicitud = new ConfigurarCajasYTiposTransaccionSolicitud
            {
                ComandoId = new ComandoId { Valor = id.ToString("D") },
                Cajas = { new CajaEntradaContrato
                {
                    CajaId = captura.CajaId, OficinaId = captura.OficinaId, Tipo = tipo,
                    LimiteEfectivo = new Dinero { Centavos = captura.LimiteEfectivoCentavos.GetValueOrDefault() },
                } },
            };
            using var llamada = cliente.ConfigurarCajasYTiposTransaccionAsync(solicitud, deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (respuesta.Error is { } error)
            {
                return new RespuestaEdicion(null, error);
            }

            if (respuesta.Exito && respuesta.TiposTransaccion.Count == 0 && respuesta.Cajas is [var caja] &&
                caja.CajaId == captura.CajaId && caja.OficinaId == captura.OficinaId && caja.Tipo == tipo &&
                caja.LimiteEfectivo?.Centavos == captura.LimiteEfectivoCentavos)
            {
                return new RespuestaEdicion(captura, null);
            }

            throw new RpcException(new Status(StatusCode.Unknown, "No se recibió un comprobante válido para la edición de la caja."));
        };
    }

    private async Task<RespuestaEdicion?> RecuperarEdicionAsync(DatosCaja captura, Guid id, CancellationToken ct)
    {
        using var llamada = Canal.Cliente<ServicioComun.ServicioComunClient>().ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } },
            deadline: Plazo(), cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        if (!estado.Encontrado || estado.Error is not null || estado.Operacion != OperacionRegistrarCaja ||
            estado.EntidadTabla != "tes_caja" || estado.RegistroId != captura.CajaId)
        {
            return null;
        }

        try
        {
            var recibo = JsonSerializer.Deserialize<SobreCaja>(estado.ResultadoJson, OpcionesEdicion)?.Respuesta;
            return recibo is { TiposTransaccion.Length: 0, Cajas: [var caja] } && caja == captura
                ? new RespuestaEdicion(captura, null) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private Task ProcesarEdicionAsync(ResultadoComandoEscritura<RespuestaEdicion> resultado,
        OficinaDatosContrato oficina, TipoCajaContrato tipo, CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            return Task.CompletedTask;
        }

        if (resultado.Valor?.Confirmada is { } dato)
        {
            var indice = _cajas.FindIndex(c => c.CajaId == dato.CajaId);
            if (indice >= 0)
            {
                _cajas[indice] = Mapear(new CajaDatosContrato
                {
                    CajaId = dato.CajaId,
                    OficinaId = dato.OficinaId,
                    Tipo = tipo,
                    LimiteEfectivo = new Dinero { Centavos = dato.LimiteEfectivoCentavos.GetValueOrDefault() },
                }, oficina);
                PaginadorCajas.RefrescarFuente(_cajas);
            }

            LimpiarCaptura();
            PublicarAviso(TipoNotificacion.Exito, $"Caja actualizada. Identificador: {dato.CajaId}.");
        }
        else
        {
            var codigo = resultado.Valor?.Error?.Codigo ?? resultado.CodigoError;
            PublicarAviso(TipoNotificacion.Error, resultado.Valor?.Error?.Mensaje ?? resultado.Mensaje ??
                "No se pudo confirmar el cambio de la caja.", codigo);
            NotificarErrorSesion(codigo);
        }

        return Task.CompletedTask;
    }

    private sealed record DatosCaja(string CajaId, string OficinaId, string Tipo, long? LimiteEfectivoCentavos);
    private sealed record RespuestaEdicion(DatosCaja? Confirmada, Error? Error);
    private sealed record SobreCaja(ReciboCaja? Respuesta);
    private sealed record ReciboCaja(DatosCaja[]? Cajas, JsonElement[]? TiposTransaccion);
}
