using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace SICAFIN.Desktop.Controls.Dialogs;

/// <summary>
/// Pestaña de auditoría de solo lectura (equivale a clients-view/audit-trail
/// y a AuditoriaComando de SICAFIN). El formato de cada entrada lo define
/// el consumidor vía <see cref="EntryTemplate"/>.
/// </summary>
public sealed partial class AuditTab : UserControl
{
    public static readonly StyledProperty<IEnumerable?> EntriesProperty =
        AvaloniaProperty.Register<AuditTab, IEnumerable?>(nameof(Entries));

    public static readonly StyledProperty<IDataTemplate?> EntryTemplateProperty =
        AvaloniaProperty.Register<AuditTab, IDataTemplate?>(nameof(EntryTemplate));

    public static readonly StyledProperty<string> EmptyTitleProperty =
        AvaloniaProperty.Register<AuditTab, string>(nameof(EmptyTitle), "Sin movimientos");

    public static readonly StyledProperty<string> EmptyMessageProperty =
        AvaloniaProperty.Register<AuditTab, string>(nameof(EmptyMessage), "Aún no hay eventos de auditoría.");

    public IEnumerable? Entries
    {
        get => GetValue(EntriesProperty);
        set => SetValue(EntriesProperty, value);
    }

    public IDataTemplate? EntryTemplate
    {
        get => GetValue(EntryTemplateProperty);
        set => SetValue(EntryTemplateProperty, value);
    }

    public string EmptyTitle
    {
        get => GetValue(EmptyTitleProperty);
        set => SetValue(EmptyTitleProperty, value);
    }

    public string EmptyMessage
    {
        get => GetValue(EmptyMessageProperty);
        set => SetValue(EmptyMessageProperty, value);
    }

    public AuditTab()
    {
        InitializeComponent();
        UpdateEmptyVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EntriesProperty)
        {
            UpdateEmptyVisibility();
        }
    }

    private void UpdateEmptyVisibility()
    {
        var empty = this.FindControl<Controls.Primitives.EmptyState>("EmptyPanel");
        if (empty is not null)
        {
            empty.IsVisible = !Colecciones.TieneElementos(Entries);
        }
    }
}
