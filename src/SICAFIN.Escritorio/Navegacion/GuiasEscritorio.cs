using System.Collections.Frozen;

namespace SICAFIN.Escritorio.Navegacion;

internal sealed record PasoGuia(string Titulo, string Explicacion, Type? TipoPantalla = null, string? Ancla = null, string? NombreObjetivo = null);

internal sealed record GrupoGuia(string Id, string Seccion, string Titulo, string Descripcion, IReadOnlyList<PasoGuia> Pasos);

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
