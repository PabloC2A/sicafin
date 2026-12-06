using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Dominio.TiposCompartidos;

/// <summary>Canton catalog entry belonging to a province.</summary>
public sealed class Canton
{
    public const int LongitudMaximaIdentificador = 30;
    public const int LongitudMaximaNombre = 200;

    private Canton(string cantonId, string provinciaId, string nombre)
    {
        CantonId = cantonId;
        ProvinciaId = provinciaId;
        Nombre = nombre;
    }

    public string CantonId { get; }

    public string ProvinciaId { get; private set; }

    public string Nombre { get; private set; }

    public static Resultado<Canton> Crear(string? cantonId, string? provinciaId, string? nombre)
    {
        var idValido = TextoObligatorio.Validar(
            cantonId, LongitudMaximaIdentificador, "E-REG-CANTON-ID", "el identificador del cantón");
        if (idValido.EsFallo)
        {
            return idValido.Error;
        }

        var provinciaValida = TextoObligatorio.Validar(
            provinciaId, LongitudMaximaIdentificador, "E-REG-CANTON-PROVINCIA", "el identificador de la provincia");
        if (provinciaValida.EsFallo)
        {
            return provinciaValida.Error;
        }

        var nombreValido = TextoObligatorio.Validar(
            nombre, LongitudMaximaNombre, "E-REG-CANTON-NOMBRE", "el nombre del cantón");
        return nombreValido.EsFallo
            ? nombreValido.Error
            : new Canton(idValido.Valor, provinciaValida.Valor, nombreValido.Valor);
    }

    public static Canton Reconstruir(string cantonId, string provinciaId, string nombre) =>
        new(cantonId, provinciaId, nombre);

    public Resultado Actualizar(string? provinciaId, string? nombre)
    {
        var provinciaValida = TextoObligatorio.Validar(
            provinciaId, LongitudMaximaIdentificador, "E-REG-CANTON-PROVINCIA", "el identificador de la provincia");
        if (provinciaValida.EsFallo)
        {
            return provinciaValida.Error;
        }

        var nombreValido = TextoObligatorio.Validar(
            nombre, LongitudMaximaNombre, "E-REG-CANTON-NOMBRE", "el nombre del cantón");
        if (nombreValido.EsFallo)
        {
            return nombreValido.Error;
        }

        ProvinciaId = provinciaValida.Valor;
        Nombre = nombreValido.Valor;
        return Resultado.Exito();
    }
}
