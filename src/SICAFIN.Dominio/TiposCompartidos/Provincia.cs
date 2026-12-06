using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Dominio.TiposCompartidos;

/// <summary>Provincia catalog entry for Ecuador's territorial division.</summary>
public sealed class Provincia
{
    public const int LongitudMaximaIdentificador = 30;
    public const int LongitudMaximaNombre = 200;

    private Provincia(string provinciaId, string nombre)
    {
        ProvinciaId = provinciaId;
        Nombre = nombre;
    }

    public string ProvinciaId { get; }

    public string Nombre { get; private set; }

    public static Resultado<Provincia> Crear(string? provinciaId, string? nombre)
    {
        var idValido = TextoObligatorio.Validar(
            provinciaId, LongitudMaximaIdentificador, "E-REG-PROVINCIA-ID", "el identificador de la provincia");
        if (idValido.EsFallo)
        {
            return idValido.Error;
        }

        var nombreValido = TextoObligatorio.Validar(
            nombre, LongitudMaximaNombre, "E-REG-PROVINCIA-NOMBRE", "el nombre de la provincia");
        return nombreValido.EsFallo
            ? nombreValido.Error
            : new Provincia(idValido.Valor, nombreValido.Valor);
    }

    public static Provincia Reconstruir(string provinciaId, string nombre) =>
        new(provinciaId, nombre);

    public Resultado Actualizar(string? nombre)
    {
        var nombreValido = TextoObligatorio.Validar(
            nombre, LongitudMaximaNombre, "E-REG-PROVINCIA-NOMBRE", "el nombre de la provincia");
        if (nombreValido.EsFallo)
        {
            return nombreValido.Error;
        }

        Nombre = nombreValido.Valor;
        return Resultado.Exito();
    }
}
