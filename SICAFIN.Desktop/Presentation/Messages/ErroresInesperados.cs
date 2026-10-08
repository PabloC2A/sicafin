using System;
using Microsoft.Extensions.Logging;

namespace SICAFIN.Desktop.Presentation.Messages;

/// <summary>
/// Registro único de errores inesperados de presentación (bugs o fallos técnicos; las
/// reglas de negocio llegan como Resultado fallido). Registra la excepción completa con
/// una referencia corta y devuelve un mensaje para el operador sin texto técnico: la
/// referencia permite a soporte ubicar el detalle en el log.
/// </summary>
public static partial class ErroresInesperados
{
    public const string MensajeBase =
        "No se pudo completar la operación. Verifique los datos e intente nuevamente.";

    public static string Registrar(ILogger logger, Exception ex, string? contexto = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(ex);

        var referencia = Guid.CreateVersion7().ToString("N")[^8..].ToUpperInvariant();
        LogErrorInesperado(logger, contexto ?? "Operación de pantalla", referencia, ex);
        return $"{MensajeBase} Si el problema persiste, informe la referencia {referencia}.";
    }

    [LoggerMessage(EventId = 9001, Level = LogLevel.Error,
        Message = "Error inesperado en {Contexto} (referencia {Referencia}).")]
    private static partial void LogErrorInesperado(
        ILogger logger, string contexto, string referencia, Exception ex);
}
