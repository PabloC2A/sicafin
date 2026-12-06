using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Relationship type catalog entry for links between people.</summary>
public sealed class TipoRelacion
{
    public const int LongitudMaximaCodigo = 30;

    private TipoRelacion(Guid tipoRelacionId, string codigo, int gradoMaximo)
    {
        TipoRelacionId = tipoRelacionId;
        Codigo = codigo;
        GradoMaximo = gradoMaximo;
    }

    public Guid TipoRelacionId { get; }

    public string Codigo { get; private set; }

    public int GradoMaximo { get; private set; }

    public static Resultado<TipoRelacion> Crear(Guid tipoRelacionId, string? codigo, int gradoMaximo)
    {
        if (tipoRelacionId == Guid.Empty)
        {
            return Error.Funcional("E-PER-TIPO-RELACION-ID", "El identificador del tipo de relación no es válido.");
        }

        var codigoValido = TextoObligatorio.Validar(
            codigo, LongitudMaximaCodigo, "E-PER-TIPO-RELACION-CODIGO", "el código del tipo de relación");
        if (codigoValido.EsFallo)
        {
            return codigoValido.Error;
        }

        return gradoMaximo < 0
            ? Error.Funcional("E-PER-TIPO-RELACION-GRADO", "El grado máximo de la relación no puede ser negativo.")
            : new TipoRelacion(tipoRelacionId, codigoValido.Valor, gradoMaximo);
    }

    public static TipoRelacion Reconstruir(Guid tipoRelacionId, string codigo, int gradoMaximo) =>
        new(tipoRelacionId, codigo, gradoMaximo);

    public Resultado Actualizar(string? codigo, int gradoMaximo)
    {
        var codigoValido = TextoObligatorio.Validar(
            codigo, LongitudMaximaCodigo, "E-PER-TIPO-RELACION-CODIGO", "el código del tipo de relación");
        if (codigoValido.EsFallo)
        {
            return codigoValido.Error;
        }

        if (gradoMaximo < 0)
        {
            return Error.Funcional("E-PER-TIPO-RELACION-GRADO", "El grado máximo de la relación no puede ser negativo.");
        }

        Codigo = codigoValido.Valor;
        GradoMaximo = gradoMaximo;
        return Resultado.Exito();
    }
}
