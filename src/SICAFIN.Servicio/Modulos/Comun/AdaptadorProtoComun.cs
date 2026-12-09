using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Servicio.Modulos.Comun;

/// <summary>
/// Utilidades comunes para adaptadores gRPC: conversión uniforme de errores de aplicación,
/// fechas ISO (<c>yyyy-MM-dd</c>) e identificadores UUID.
/// </summary>
public static class AdaptadorProtoComun
{
    /// <summary>Construye un <see cref="Error"/> protobuf desde una <see cref="RespuestaAplicacion{T}"/> fallida.</summary>
    public static Error CrearError<T>(
        RespuestaAplicacion<T> respuesta,
        string codigoPorDefecto = "E-SER-OPERACION",
        string mensajePorDefecto = "No se pudo completar la operación solicitada.")
    {
        ArgumentNullException.ThrowIfNull(respuesta);

        return new Error
        {
            Codigo = string.IsNullOrWhiteSpace(respuesta.Error?.Codigo) ? codigoPorDefecto : respuesta.Error.Codigo,
            Mensaje = string.IsNullOrWhiteSpace(respuesta.Error?.Mensaje) ? mensajePorDefecto : respuesta.Error.Mensaje,
            Tipo = (respuesta.Error?.EsTecnico ?? false) ? TipoError.Tecnico : TipoError.Funcional,
        };
    }

    /// <summary>Intenta parsear un UUID en texto, devolviendo <c>null</c> si es vacío o inválido.</summary>
    public static Guid? ParsearGuidOpcional(string? texto) =>
        Guid.TryParse(texto, out var id) && id != Guid.Empty ? id : null;

    /// <summary>Intenta parsear una fecha ISO (<c>yyyy-MM-dd</c>).</summary>
    public static DateOnly? ParsearFechaIso(string? texto) =>
        DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : null;

    /// <summary>Formatea una fecha como ISO <c>yyyy-MM-dd</c>.</summary>
    public static string FormatearFechaIso(DateOnly fecha) =>
        fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Formatea una fecha opcional como ISO <c>yyyy-MM-dd</c> o cadena vacía.</summary>
    public static string FormatearFechaIsoOpcional(DateOnly? fecha) =>
        fecha is { } valor ? FormatearFechaIso(valor) : string.Empty;
}
