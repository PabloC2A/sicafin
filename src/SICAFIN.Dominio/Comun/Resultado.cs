using System.Diagnostics.CodeAnalysis;

namespace SICAFIN.Dominio.Comun;

/// <summary>Clasificación de un error en operaciones de negocio o infraestructura (U-01 CA-1).</summary>
public enum TipoError
{
    /// <summary>Rechazo de regla de negocio o validación de dominio/base.</summary>
    Funcional,

    /// <summary>Incidencia técnica recuperable o de infraestructura.</summary>
    Tecnico,
}

/// <summary>
/// Error estructurado con código estable y mensaje claro en español; sustituye excepciones para el
/// flujo de negocio (U-01 CA-1).
/// </summary>
[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords",
    Justification = "Lenguaje Ubicuo de SICAFIN en español (DEC-06, U-01 CA-1).")]
public sealed record Error
{
    private Error(string codigo, string mensaje, TipoError tipo)
    {
        Codigo = codigo;
        Mensaje = mensaje;
        Tipo = tipo;
    }

    /// <summary>Código estable (por ejemplo <c>E-SEG-SESION</c>).</summary>
    public string Codigo { get; }

    /// <summary>Mensaje descriptivo en español completo, sin detalles internos.</summary>
    public string Mensaje { get; }

    /// <summary>Naturaleza funcional o técnica del rechazo.</summary>
    public TipoError Tipo { get; }

    /// <summary>Crea un error funcional de regla de negocio.</summary>
    public static Error Funcional(string codigo, string mensaje)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(mensaje);
        return new Error(codigo, mensaje, TipoError.Funcional);
    }

    /// <summary>Crea un error técnico de infraestructura o disponibilidad.</summary>
    public static Error Tecnico(string codigo, string mensaje)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(mensaje);
        return new Error(codigo, mensaje, TipoError.Tecnico);
    }
}

/// <summary>Resultado sin valor de retorno (éxito o <see cref="Comun.Error"/>).</summary>
public sealed class Resultado
{
    private readonly Error? _error;

    private Resultado()
    {
        EsExito = true;
    }

    private Resultado(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        EsExito = false;
        _error = error;
    }

    /// <summary>Indica si la operación concluyó sin errores.</summary>
    public bool EsExito { get; }

    /// <summary>Indica si la operación fue rechazada.</summary>
    public bool EsFallo => !EsExito;

    /// <summary>Error asociado cuando <see cref="EsFallo"/> es verdadero.</summary>
    public Error Error => _error ?? throw new InvalidOperationException("Un resultado exitoso no contiene error.");

    /// <summary>Crea un resultado exitoso.</summary>
    public static Resultado Exito() => new();

    /// <summary>Crea un resultado fallido.</summary>
    public static Resultado Fallo(Error error) => new(error);

    /// <summary>Convierte un <see cref="Comun.Error"/> en un resultado fallido.</summary>
    public static Resultado DesdeError(Error error) => Fallo(error);

    /// <summary>Conversión implícita desde <see cref="Comun.Error"/>.</summary>
    public static implicit operator Resultado(Error error) => Fallo(error);
}

/// <summary>Resultado tipado de una operación de dominio o aplicación (U-01 CA-1).</summary>
/// <typeparam name="T">Tipo del valor devuelto en caso de éxito.</typeparam>
[SuppressMessage("Design", "CA1000:Do not declare static members on generic types",
    Justification = "Fábricas estáticas idiomáticas de Resultado<T> (U-01 CA-1).")]
public sealed class Resultado<T>
{
    private readonly T? _valor;
    private readonly Error? _error;

    private Resultado(T valor)
    {
        EsExito = true;
        _valor = valor;
    }

    private Resultado(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        EsExito = false;
        _error = error;
    }

    /// <summary>Indica si la operación concluyó sin errores.</summary>
    public bool EsExito { get; }

    /// <summary>Indica si la operación fue rechazada.</summary>
    public bool EsFallo => !EsExito;

    /// <summary>Valor devuelto cuando <see cref="EsExito"/> es verdadero.</summary>
    public T Valor => EsExito
        ? _valor!
        : throw new InvalidOperationException("Un resultado fallido no contiene valor.");

    /// <summary>Error asociado cuando <see cref="EsFallo"/> es verdadero.</summary>
    public Error Error => _error
        ?? throw new InvalidOperationException("Un resultado exitoso no contiene error.");

    /// <summary>Crea un resultado exitoso con <paramref name="valor"/>.</summary>
    public static Resultado<T> Exito(T valor) => new(valor);

    /// <summary>Crea un resultado fallido con <paramref name="error"/>.</summary>
    public static Resultado<T> Fallo(Error error) => new(error);

    /// <summary>Convierte un valor en resultado exitoso.</summary>
    public static Resultado<T> DesdeValor(T valor) => Exito(valor);

    /// <summary>Convierte un error en resultado fallido.</summary>
    public static Resultado<T> DesdeError(Error error) => Fallo(error);

    /// <summary>Transforma el valor si el resultado es exitoso; propaga el error si falló.</summary>
    public Resultado<TResultado> Mapear<TResultado>(Func<T, TResultado> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return EsExito ? Resultado<TResultado>.Exito(selector(Valor)) : Resultado<TResultado>.Fallo(Error);
    }

    /// <summary>Conversión implícita desde un valor.</summary>
    public static implicit operator Resultado<T>(T valor) => Exito(valor);

    /// <summary>Conversión implícita desde un <see cref="Comun.Error"/>.</summary>
    public static implicit operator Resultado<T>(Error error) => Fallo(error);
}
