using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Dominio.TiposCompartidos;

public enum TipoParroquia
{
    Urbana,
    Rural,
}

/// <summary>Parish catalog entry belonging to a canton.</summary>
public sealed class Parroquia
{
    public const int LongitudMaximaIdentificador = 30;
    public const int LongitudMaximaNombre = 200;

    private Parroquia(string parroquiaId, string cantonId, string nombre, TipoParroquia tipo)
    {
        ParroquiaId = parroquiaId;
        CantonId = cantonId;
        Nombre = nombre;
        Tipo = tipo;
    }

    public string ParroquiaId { get; }

    public string CantonId { get; private set; }

    public string Nombre { get; private set; }

    public TipoParroquia Tipo { get; private set; }

    public static Resultado<Parroquia> Crear(
        string? parroquiaId,
        string? cantonId,
        string? nombre,
        TipoParroquia tipo)
    {
        var idValido = TextoObligatorio.Validar(
            parroquiaId, LongitudMaximaIdentificador, "E-REG-PARROQUIA-ID", "el identificador de la parroquia");
        if (idValido.EsFallo)
        {
            return idValido.Error;
        }

        var cantonValido = TextoObligatorio.Validar(
            cantonId, LongitudMaximaIdentificador, "E-REG-PARROQUIA-CANTON", "el identificador del cantón");
        if (cantonValido.EsFallo)
        {
            return cantonValido.Error;
        }

        var nombreValido = TextoObligatorio.Validar(
            nombre, LongitudMaximaNombre, "E-REG-PARROQUIA-NOMBRE", "el nombre de la parroquia");
        if (nombreValido.EsFallo)
        {
            return nombreValido.Error;
        }

        return !Enum.IsDefined(tipo)
            ? Error.Funcional("E-REG-PARROQUIA-TIPO", "El tipo de parroquia no es válido.")
            : new Parroquia(idValido.Valor, cantonValido.Valor, nombreValido.Valor, tipo);
    }

    public static Parroquia Reconstruir(string parroquiaId, string cantonId, string nombre, TipoParroquia tipo) =>
        new(parroquiaId, cantonId, nombre, tipo);

    public static Resultado<TipoParroquia> ParsearTipo(string? texto) =>
        (texto ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "URBANA" => TipoParroquia.Urbana,
            "RURAL" => TipoParroquia.Rural,
            _ => Error.Funcional("E-REG-PARROQUIA-TIPO", "El tipo de parroquia debe ser URBANA o RURAL."),
        };

    public string TipoComoTexto() => Tipo switch
    {
        TipoParroquia.Urbana => "URBANA",
        TipoParroquia.Rural => "RURAL",
        _ => throw new ArgumentOutOfRangeException(nameof(Tipo), Tipo, "El tipo de parroquia no es válido."),
    };

    public Resultado Actualizar(string? cantonId, string? nombre, TipoParroquia tipo)
    {
        var cantonValido = TextoObligatorio.Validar(
            cantonId, LongitudMaximaIdentificador, "E-REG-PARROQUIA-CANTON", "el identificador del cantón");
        if (cantonValido.EsFallo)
        {
            return cantonValido.Error;
        }

        var nombreValido = TextoObligatorio.Validar(
            nombre, LongitudMaximaNombre, "E-REG-PARROQUIA-NOMBRE", "el nombre de la parroquia");
        if (nombreValido.EsFallo)
        {
            return nombreValido.Error;
        }

        if (!Enum.IsDefined(tipo))
        {
            return Error.Funcional("E-REG-PARROQUIA-TIPO", "El tipo de parroquia no es válido.");
        }

        CantonId = cantonValido.Valor;
        Nombre = nombreValido.Valor;
        Tipo = tipo;
        return Resultado.Exito();
    }
}
