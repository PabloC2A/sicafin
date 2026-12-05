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

    public string CantonId { get; }

    public string Nombre { get; }

    public TipoParroquia Tipo { get; }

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
}
