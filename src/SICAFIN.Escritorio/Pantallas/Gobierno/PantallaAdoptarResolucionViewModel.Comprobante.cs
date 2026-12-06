using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D4;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaAdoptarResolucionViewModel
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private static DatosComprobacion EvidenciaEsperada(AdoptarResolucionSolicitud solicitud, string materia) =>
        new(Guid.ParseExact(solicitud.SesionId, "D"), solicitud.Numero, materia, HuellaTexto(solicitud.Texto),
            solicitud.VotosFavor, solicitud.VotosContra, solicitud.Abstenciones, solicitud.VotoSecreto, solicitud.VotoDirimentePresidente,
            solicitud.Acta.HuellaSha256Esperada, solicitud.Acta.TamanoBytesDeclarado);

    private Func<Guid, CancellationToken, Task<RespuestaCaptura>> CrearEnvio(AdoptarResolucionSolicitud solicitud, DatosComprobacion esperado)
    {
        var cliente = Canal.ClienteConSesionFijada<ServicioGobierno.ServicioGobiernoClient>();
        return (id, ct) => EnviarAsync(cliente, solicitud, esperado, id, ct);
    }

    // El verificador conserva solo datos de comprobación, no la solicitud con los bytes del acta.
    private Func<Guid, bool, CancellationToken, Task<RespuestaCaptura?>> CrearVerificador(DatosComprobacion esperado) =>
        (id, _, ct) => RecuperarAsync(esperado, id, ct);

    private async Task<RespuestaCaptura> EnviarAsync(ServicioGobierno.ServicioGobiernoClient cliente,
        AdoptarResolucionSolicitud solicitud, DatosComprobacion esperado, Guid id, CancellationToken ct)
    {
        var captura = solicitud.Clone();
        captura.ComandoId = new ComandoId { Valor = id.ToString("D") };
        using var llamada = cliente.AdoptarResolucionAsync(captura, deadline: Plazo(), cancellationToken: ct);
        var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
        if (respuesta.Error is { } error)
        {
            return new RespuestaCaptura(null, error);
        }

        if (respuesta.Exito && respuesta.Resolucion is { } r
            && r.Materia == captura.Materia && r.TipoEfecto == TipoEfectoMonetarioResolucionContrato.TipoEfectoMonetarioNinguno
            && r.ConceptoCargoId.Length == 0 && r.CargoSocioCondonadoId.Length == 0
            && EsUuid(r.ResolucionId, out var resolucion) && EsUuid(r.ArchivoId, out var archivo)
            && EsUuid(r.SesionId, out var sesion)
            && esperado == new DatosComprobacion(sesion, r.Numero, esperado.Materia, HuellaTexto(r.Texto),
                r.VotosFavor, r.VotosContra, r.Abstenciones, r.VotoSecreto, r.VotoDirimentePresidente, r.HuellaActaSha256, r.TamanoActaBytes))
        {
            return new RespuestaCaptura(new Comprobante(resolucion, archivo, esperado.HuellaActa), null);
        }

        if (respuesta.Exito)
        {
            // El éxito sin evidencia válida puede corresponder a una escritura persistida.
            // Unknown activa la consulta del comando original sin otro envío del acta.
            throw new RpcException(new Status(StatusCode.Unknown, "El servicio informó éxito sin un comprobante válido."));
        }

        return new RespuestaCaptura(null, new Error { Mensaje = "El servicio no devolvió un comprobante válido para esta resolución." });
    }

    private async Task<RespuestaCaptura?> RecuperarAsync(DatosComprobacion esperado, Guid id, CancellationToken ct)
    {
        var cliente = Canal.Cliente<ServicioComun.ServicioComunClient>();
        using var llamada = cliente.ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } },
            deadline: Plazo(), cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        if (!estado.Encontrado || estado.Error is not null || estado.Operacion != Operacion || estado.EntidadTabla != Tabla ||
            !EsUuid(estado.RegistroId, out var idResolucion))
        {
            return null;
        }

        try
        {
            var registro = JsonSerializer.Deserialize<ResolucionPersistida>(estado.ResultadoJson, OpcionesJson);
            if (registro is not { TipoEfecto: 0, ConceptoCargoId: null, CargoSocioCondonadoId: null } ||
                registro.ResolucionId != idResolucion || registro.ArchivoId == Guid.Empty ||
                registro.SesionId != esperado.SesionId || registro.Numero != esperado.Numero || registro.Materia != esperado.Materia
                || HuellaTexto(registro.Texto) != esperado.HuellaTexto || registro.VotosFavor != esperado.Favor
                || registro.VotosContra != esperado.Contra || registro.Abstenciones != esperado.Abstenciones
                || registro.VotoSecreto != esperado.Secreto || registro.VotoDirimentePresidente != esperado.Dirimente
                || registro.HuellaActaSha256 != esperado.HuellaActa || registro.TamanoActaBytes != esperado.Tamano)
            {
                return null;
            }

            return new RespuestaCaptura(new Comprobante(idResolucion, registro.ArchivoId, esperado.HuellaActa), null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void ProcesarResultado(ResultadoComandoEscritura<RespuestaCaptura> resultado)
    {
        if (resultado.Estado == EstadoComandoEscritura.Confirmado && resultado.Valor?.Confirmado is { } comprobante)
        {
            LimpiarFormulario();
            PublicarAviso(TipoNotificacion.Exito,
                $"Resolución registrada. Identificador: {comprobante.ResolucionId:D}. Acta: {comprobante.ArchivoId:D}. SHA-256: {comprobante.Huella}.");
            return;
        }

        var error = resultado.Valor?.Error;
        var codigo = error?.Codigo ?? resultado.CodigoError;
        var mensaje = error?.Mensaje ?? resultado.Mensaje;
        PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje) ? "No se pudo confirmar la resolución." : mensaje, codigo);
        NotificarErrorSesion(codigo);
    }

    private DateTime Plazo() => Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15));

    private static bool EsUuid(string valor, out Guid id) => Guid.TryParseExact(valor, "D", out id) && id != Guid.Empty;

    private static string HuellaTexto(string? texto)
    {
        if (texto is not { Length: > 0 and <= 2000 })
        {
            return string.Empty;
        }

        Span<byte> utf8 = stackalloc byte[Encoding.UTF8.GetByteCount(texto)];
        Encoding.UTF8.GetBytes(texto, utf8);
        var huella = Convert.ToHexStringLower(SHA256.HashData(utf8));
        CryptographicOperations.ZeroMemory(utf8);
        return huella;
    }

    private sealed record DatosComprobacion(Guid SesionId, string Numero, string Materia, string HuellaTexto,
        int Favor, int Contra, int Abstenciones, bool Secreto, bool Dirimente, string HuellaActa, long Tamano);
    private sealed record ResolucionPersistida(Guid ResolucionId, Guid SesionId, Guid ArchivoId, string? Numero, string? Materia,
        string? Texto, int? VotosFavor, int? VotosContra, int? Abstenciones, bool? VotoSecreto, bool? VotoDirimentePresidente,
        string? HuellaActaSha256, long? TamanoActaBytes, int? TipoEfecto, Guid? ConceptoCargoId, Guid? CargoSocioCondonadoId);
    private sealed record Comprobante(Guid ResolucionId, Guid ArchivoId, string Huella);
    private sealed record RespuestaCaptura(Comprobante? Confirmado, Error? Error);
}
