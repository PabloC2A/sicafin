using System.Collections.Frozen;

namespace SICAFIN.Escritorio.Navegacion;

internal sealed record PasoGuia(string Titulo, string Explicacion);

internal sealed record GuiaEscritorio(string Titulo, string Temas, IReadOnlyList<PasoGuia> Pasos);

internal static partial class GuiasEscritorio
{
    private static readonly FrozenDictionary<Type, GuiaEscritorio> PorPantalla = CrearInstitucion()
        .Concat(CrearCumplimiento())
        .Concat(CrearContabilidad())
        .Concat(CrearAdministracion())
        .Concat(CrearPantallasInstitucionales())
        .ToFrozenDictionary();

    internal static GuiaEscritorio? Para(IPantalla? pantalla) =>
        pantalla is null ? null : ParaTipo(pantalla.GetType());

    internal static GuiaEscritorio? ParaTipo(Type tipo) => PorPantalla.GetValueOrDefault(tipo);
}
