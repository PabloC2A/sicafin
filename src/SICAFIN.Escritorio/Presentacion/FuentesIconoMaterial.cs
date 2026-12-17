using System.Collections.Concurrent;
using Avalonia.Media;
using FluentAvalonia.UI.Controls;
using Material.Icons;

namespace SICAFIN.Escritorio.Presentacion;

internal static class FuentesIconoMaterial
{
    private static readonly ConcurrentDictionary<MaterialIconKind, Geometry> Geometrias = new();

    internal static FAPathIconSource Crear(MaterialIconKind icono) =>
        new()
        {
            Data = Geometrias.GetOrAdd(icono, static kind =>
                Geometry.Parse(MaterialIconDataProvider.GetData(kind))),
        };
}
