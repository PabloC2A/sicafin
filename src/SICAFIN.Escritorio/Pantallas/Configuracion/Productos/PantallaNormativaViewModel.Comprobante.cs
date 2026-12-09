using System.Globalization;
using System.Text.Json;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaNormativaViewModel
{
    private static readonly JsonSerializerOptions OpcionesComprobante = new(JsonSerializerDefaults.Web);

    private Func<Guid, CancellationToken, Task<RespuestaCambio>> CrearEnvioCambio(
        CapturaCambio captura, EvaluacionRiesgoProductoDatos? evaluacion)
    {
        var cliente = Canal.ClienteConSesionFijada<ServicioNormasYParametros.ServicioNormasYParametrosClient>();
        return (id, token) => EnviarCambioAsync(cliente, captura, evaluacion, id, token);
    }

    // La verificación pendiente no retiene el texto de la evaluación ni el cliente que envió la captura.
    private Func<Guid, bool, CancellationToken, Task<RespuestaCambio?>> CrearVerificadorCambio(CapturaCambio captura) =>
        (id, _, token) => RecuperarCambioAsync(captura, id, token);

    private async Task<RespuestaCambio> EnviarCambioAsync(
        ServicioNormasYParametros.ServicioNormasYParametrosClient cliente, CapturaCambio captura,
        EvaluacionRiesgoProductoDatos? evaluacion, Guid id, CancellationToken ct)
    {
        var comando = new ComandoId { Valor = id.ToString("D") };
        var productoId = captura.Producto.ToString("D");
        var resolucionId = captura.Resolucion.ToString("D");
        var plazo = Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15));
        if (captura.Accion == AccionProductoAhorro.FijarTasa)
        {
            using var llamada = cliente.FijarTasaAhorroAsync(new FijarTasaAhorroSolicitud
            {
                ComandoId = comando,
                ProductoId = productoId,
                ResolucionId = resolucionId,
                TasaNominalAnualMillonesimas = captura.Tasa,
                VigenteDesde = captura.Fecha,
            }, deadline: plazo, cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            var tasa = respuesta.Tasa;
            return LeerRespuesta(captura, respuesta.Error, tasa is null ? null : new ComprobanteTasa(
                Uuid(tasa.TasaId), Uuid(tasa.ComponenteId), tasa.TasaNominalAnualMillonesimas,
                tasa.VigenteDesde, Uuid(tasa.ResolucionId)));
        }

        using var llamadaProducto = captura.Accion switch
        {
            AccionProductoAhorro.Activar => cliente.ActivarProductoAhorroAsync(new ActivarProductoAhorroSolicitud
            {
                ComandoId = comando,
                ProductoId = productoId,
                ResolucionId = resolucionId,
                EvaluacionRiesgo = evaluacion,
            }, deadline: plazo, cancellationToken: ct),
            AccionProductoAhorro.Suspender => cliente.SuspenderProductoAhorroAsync(new SuspenderProductoAhorroSolicitud
            {
                ComandoId = comando,
                ProductoId = productoId,
                ResolucionId = resolucionId,
            }, deadline: plazo, cancellationToken: ct),
            AccionProductoAhorro.Retirar => cliente.RetirarProductoAhorroAsync(new RetirarProductoAhorroSolicitud
            {
                ComandoId = comando,
                ProductoId = productoId,
                ResolucionId = resolucionId,
                VigenteHasta = captura.Fecha,
            }, deadline: plazo, cancellationToken: ct),
            _ => throw new ArgumentOutOfRangeException(nameof(captura)),
        };
        var resultado = await llamadaProducto.ResponseAsync.ConfigureAwait(false);
        var producto = resultado.Producto;
        return LeerRespuesta(captura, resultado.Error, producto is null ? null : new ComprobanteProducto(
            Uuid(producto.ProductoId), producto.Estado, Uuid(producto.ResolucionId), producto.VigenteHasta));
    }

    private static RespuestaCambio LeerRespuesta(CapturaCambio captura, Error? error, ComprobanteCambio? comprobante)
    {
        if (error is not null)
        {
            return new RespuestaCambio(null, error);
        }

        // Sin un comprobante válido se consulta el comando original, sin repetir una escritura posiblemente confirmada.
        return Validar(captura, comprobante)
            ?? throw new RpcException(new Status(StatusCode.Unknown, "El servicio no devolvió un comprobante válido."));
    }

    private async Task<RespuestaCambio?> RecuperarCambioAsync(CapturaCambio captura, Guid id, CancellationToken ct)
    {
        using var llamada = Canal.Cliente<ServicioComun.ServicioComunClient>().ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } },
            deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        var registro = Uuid(estado.RegistroId);
        if (!estado.Encontrado || estado.Error is not null || estado.Operacion != captura.Operacion ||
            estado.EntidadTabla != captura.Tabla || registro == Guid.Empty)
        {
            return null;
        }

        try
        {
            ComprobanteCambio? comprobante = captura.Accion == AccionProductoAhorro.FijarTasa
                ? JsonSerializer.Deserialize<RegistroD12<ComprobanteTasa>>(estado.ResultadoJson, OpcionesComprobante)?.Respuesta
                : JsonSerializer.Deserialize<RegistroD12<ComprobanteProducto>>(estado.ResultadoJson, OpcionesComprobante)?.Respuesta;
            return comprobante?.Registro == registro ? Validar(captura, comprobante) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static RespuestaCambio? Validar(CapturaCambio captura, ComprobanteCambio? comprobante) => comprobante switch
    {
        ComprobanteTasa tasa when captura.Accion == AccionProductoAhorro.FijarTasa && tasa.TasaId != Guid.Empty &&
            tasa.ComponenteId == captura.Componente && tasa.ResolucionId == captura.Resolucion &&
            tasa.TasaNominalAnualMillonesimas == captura.Tasa && tasa.VigenteDesde == captura.Fecha =>
                new RespuestaCambio(tasa.TasaId, null),
        ComprobanteProducto producto when captura.Accion != AccionProductoAhorro.FijarTasa &&
            producto.ProductoId == captura.Producto && producto.ResolucionId == captura.Resolucion &&
            producto.Estado == captura.EstadoEsperado &&
            (captura.Accion != AccionProductoAhorro.Retirar ||
                DateOnly.TryParseExact(producto.VigenteHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) &&
                (captura.Fecha.Length == 0 || producto.VigenteHasta == captura.Fecha)) =>
                new RespuestaCambio(producto.ProductoId, null),
        _ => null,
    };

    private Task ProcesarCambioAsync(ResultadoComandoEscritura<RespuestaCambio> resultado, CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            return Task.CompletedTask;
        }

        if (resultado.Estado == EstadoComandoEscritura.Confirmado && resultado.Valor?.Confirmado is { } registro)
        {
            LimpiarCambio();
            Productos = [];
            PublicarAviso(TipoNotificacion.Exito,
                $"Cambio confirmado. Identificador: {registro:D}. Consulte los productos para actualizar el listado.");
        }
        else
        {
            var error = resultado.Valor?.Error;
            var codigo = error?.Codigo ?? resultado.CodigoError;
            var mensaje = error?.Mensaje ?? resultado.Mensaje;
            PublicarAviso(TipoNotificacion.Error,
                string.IsNullOrWhiteSpace(mensaje) ? "No se pudo confirmar el cambio en el producto." : mensaje, codigo);
            NotificarErrorSesion(codigo);
        }

        return Task.CompletedTask;
    }

    private static Guid Uuid(string valor) => Guid.TryParseExact(valor, "D", out var id) ? id : Guid.Empty;

    private sealed record CapturaCambio(AccionProductoAhorro Accion, Guid Producto, Guid Componente, Guid Resolucion,
        long Tasa, string Fecha)
    {
        public string Operacion => Accion switch
        {
            AccionProductoAhorro.Activar => "ActivarProductoAhorro",
            AccionProductoAhorro.Suspender => "SuspenderProductoAhorro",
            AccionProductoAhorro.Retirar => "RetirarProductoAhorro",
            _ => "FijarTasaAhorro",
        };
        public string Tabla => Accion == AccionProductoAhorro.FijarTasa ? "aho_tasa_ahorro" : "cmp_producto_financiero";
        public string EstadoEsperado => Accion switch
        {
            AccionProductoAhorro.Activar => "ACTIVO",
            AccionProductoAhorro.Suspender => "SUSPENDIDO",
            _ => "RETIRADO",
        };
    }

    private abstract record ComprobanteCambio
    {
        public abstract Guid Registro { get; }
    }

    private sealed record ComprobanteProducto(Guid ProductoId, string? Estado, Guid ResolucionId, string? VigenteHasta) : ComprobanteCambio
    {
        public override Guid Registro => ProductoId;
    }

    private sealed record ComprobanteTasa(Guid TasaId, Guid ComponenteId, long? TasaNominalAnualMillonesimas,
        string? VigenteDesde, Guid ResolucionId) : ComprobanteCambio
    {
        public override Guid Registro => TasaId;
    }

    private sealed record RespuestaCambio(Guid? Confirmado, Error? Error);

    // D12 persiste la respuesta dentro del sobre de idempotencia, no como un DTO raíz.
    private sealed record RegistroD12<T>(T? Respuesta) where T : ComprobanteCambio;
}
