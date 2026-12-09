using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using SICAFIN.Dominio.Comun;


[assembly: InternalsVisibleTo("SICAFIN.Pruebas")]

namespace SICAFIN.Aplicacion.Comun;

/// <summary>
/// Error desacoplado de <c>SICAFIN.Dominio</c> para cruzar fronteras hacia la capa de servicio
/// (<c>ADR-034</c>).
/// </summary>
public sealed record ErrorAplicacion
{
    /// <summary>Inicializa un error de aplicación desacoplado del dominio.</summary>
    /// <param name="codigo">Código estable del error (por ejemplo <c>E-COM-COMANDO-ID</c>).</param>
    /// <param name="mensaje">Mensaje descriptivo en español orientado al consumidor.</param>
    /// <param name="esTecnico">Indica si el rechazo corresponde a infraestructura o error técnico.</param>
    public ErrorAplicacion(string codigo, string mensaje, bool esTecnico = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(mensaje);

        Codigo = codigo;
        Mensaje = mensaje;
        EsTecnico = esTecnico;
    }

    /// <summary>Código estable del error.</summary>
    public string Codigo { get; }

    /// <summary>Mensaje descriptivo en español ecuatoriano.</summary>
    public string Mensaje { get; }

    /// <summary>Indica si el error es de naturaleza técnica o de infraestructura.</summary>
    public bool EsTecnico { get; }

    /// <summary>Crea un error funcional de regla de negocio o validación.</summary>
    public static ErrorAplicacion Funcional(string codigo, string mensaje) =>
        new(codigo, mensaje, esTecnico: false);

    /// <summary>Crea un error técnico recuperable o de infraestructura.</summary>
    public static ErrorAplicacion Tecnico(string codigo, string mensaje) =>
        new(codigo, mensaje, esTecnico: true);
}

/// <summary>
/// Respuesta genérica de aplicación libre de tipos de <c>SICAFIN.Dominio</c> para adaptadores de
/// transporte (<c>ADR-034</c>).
/// </summary>
/// <typeparam name="T">Tipo de los datos devueltos en caso de éxito.</typeparam>
public sealed record RespuestaAplicacion<T>
{
    private RespuestaAplicacion(bool exito, T? datos, ErrorAplicacion? error)
    {
        Exito = exito;
        Datos = datos;
        Error = error;
    }

    /// <summary>Indica si la operación concluyó sin errores.</summary>
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Exito { get; }

    /// <summary>Indica si la operación fue rechazada.</summary>
    [MemberNotNullWhen(true, nameof(Error))]
    public bool EsFallo => !Exito;

    /// <summary>Datos proyectados cuando <see cref="Exito"/> es verdadero.</summary>
    public T? Datos { get; }

    /// <summary>Detalle del error cuando <see cref="EsFallo"/> es verdadero.</summary>
    public ErrorAplicacion? Error { get; }

    internal static RespuestaAplicacion<T> CrearExito(T datos) =>
        new(true, datos, null);

    internal static RespuestaAplicacion<T> CrearFallo(ErrorAplicacion error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(false, default, error);
    }
}

/// <summary>
/// Fábrica y adaptador de respuestas de aplicación desacopladas del dominio (patrón Factory + Adapter).
/// </summary>
public static class RespuestaAplicacion
{
    /// <summary>Adapta un <see cref="Resultado{T}"/> a una respuesta libre de tipos de dominio.</summary>
    internal static RespuestaAplicacion<T> Desde<T>(Resultado<T> resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);

        return resultado.EsExito
            ? RespuestaAplicacion<T>.CrearExito(resultado.Valor)
            : RespuestaAplicacion<T>.CrearFallo(new ErrorAplicacion(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico));
    }

    /// <summary>Crea una respuesta exitosa con los datos indicados.</summary>
    public static RespuestaAplicacion<T> Exito<T>(T datos) =>
        RespuestaAplicacion<T>.CrearExito(datos);

    /// <summary>Crea una respuesta fallida a partir de un <see cref="ErrorAplicacion"/>.</summary>
    public static RespuestaAplicacion<T> Fallo<T>(ErrorAplicacion error) =>
        RespuestaAplicacion<T>.CrearFallo(error);

    /// <summary>Crea una respuesta fallida a partir de código, mensaje y clasificación técnica.</summary>
    public static RespuestaAplicacion<T> Fallo<T>(string codigo, string mensaje, bool esTecnico = false) =>
        RespuestaAplicacion<T>.CrearFallo(new ErrorAplicacion(codigo, mensaje, esTecnico));
}
