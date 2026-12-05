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

    public string Codigo { get; }

    public int GradoMaximo { get; }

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
}
