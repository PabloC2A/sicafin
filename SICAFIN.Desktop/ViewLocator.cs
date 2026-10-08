using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System;
using Avalonia.Controls.Templates;
using Avalonia.Controls;

namespace SICAFIN.Desktop;

/// <summary>
/// Resuelve la vista de un ViewModel por convención de nombre
/// (<c>...ViewModels.X.FooViewModel</c> → <c>...Views.X.FooView</c>). La resolución
/// se cachea por tipo y un test recorre todos los ViewModels para que una vista
/// faltante falle en CI y no como "Not Found" en la pantalla del cajero.
/// </summary>
[RequiresUnreferencedCode(
    "Default implementation of ViewLocator involves reflection which may be trimmed away.",
    Url = "https://docs.avaloniaui.net/docs/concepts/view-locator")]
public sealed class ViewLocator : IDataTemplate
{
    private static readonly ConcurrentDictionary<Type, Type?> Vistas = new();

    public Control? Build(object? param)
    {
        if (param is null)
            return null;

        var vista = TipoDeVista(param.GetType());
        return vista is not null
            ? (Control)Activator.CreateInstance(vista)!
            : new TextBlock { Text = "Not Found: " + param.GetType().FullName };
    }

    public bool Match(object? data)
    {
        return data is SICAFIN.Desktop.Presentation.Lifecycle.ViewModelBase
            || data is SICAFIN.Desktop.Presentation.Validation.ObservableViewModel;
    }

    /// <summary>Tipo de la vista que corresponde al ViewModel, o <c>null</c> si no existe.</summary>
    public static Type? TipoDeVista(Type viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        return Vistas.GetOrAdd(viewModel, static vm =>
        {
            var nombre = vm.FullName!.Replace("ViewModel", "View", StringComparison.Ordinal);
            var tipo = vm.Assembly.GetType(nombre) ?? Type.GetType(nombre);
            return tipo is not null && typeof(Control).IsAssignableFrom(tipo) ? tipo : null;
        });
    }
}
