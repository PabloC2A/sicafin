using System.Collections;
using FluentAvalonia.UI.Controls;

namespace SICAFIN.Pruebas.Comun;

internal static class MenuFluentPrueba
{
    internal static string TextoMenu(FAMenuFlyoutItemBase item) => item switch
    {
        FAMenuFlyoutItem menuItem => menuItem.Text,
        FAMenuFlyoutSubItem subItem => subItem.Text,
        _ => string.Empty,
    };

    internal static FAMenuFlyoutItemBase[] Elementos(IList items) =>
        [.. items.OfType<FAMenuFlyoutItemBase>().Where(item => item is not FAMenuFlyoutSeparator)];
}
