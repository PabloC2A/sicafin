using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>
/// Traduce excepciones y rechazos de disparadores/restricciones SQLite a <see cref="Error"/> con
/// código estable y texto en español ecuatoriano sin exponer mensajes crudos del motor (U-01 CA-4).
/// </summary>
public interface ITraductorErrores
{
    /// <summary>Traduce una excepción de persistencia a un <see cref="Error"/> seguro para el cliente.</summary>
    Error Traducir(Exception excepcion);

    /// <summary>Traduce un código y mensaje del motor SQLite al <see cref="Error"/> correspondiente.</summary>
    Error TraducirRechazoBase(int codigoMotor, string mensajeMotor);
}
