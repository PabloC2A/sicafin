using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace SICAFIN.Desktop.Controls.Dialogs;

/// <summary>
/// Pestaña de documentos (equivale a shared/tabs/entity-documents-tab y
/// documents-tab de Mifos). Lista genérica + botón de adjuntar.
/// El formato de cada fila lo define el consumidor vía
/// <see cref="DocumentTemplate"/> (nombre, tipo, acciones descargar/eliminar).
/// </summary>
public partial class DocumentsTab : UserControl
{
    public static readonly StyledProperty<IEnumerable?> DocumentsProperty =
        AvaloniaProperty.Register<DocumentsTab, IEnumerable?>(nameof(Documents));

    public static readonly StyledProperty<IDataTemplate?> DocumentTemplateProperty =
        AvaloniaProperty.Register<DocumentsTab, IDataTemplate?>(nameof(DocumentTemplate));

    public static readonly StyledProperty<ICommand?> UploadCommandProperty =
        AvaloniaProperty.Register<DocumentsTab, ICommand?>(nameof(UploadCommand));

    public static readonly StyledProperty<string> UploadButtonTextProperty =
        AvaloniaProperty.Register<DocumentsTab, string>(nameof(UploadButtonText), "Adjuntar documento");

    public static readonly StyledProperty<bool> ShowUploadButtonProperty =
        AvaloniaProperty.Register<DocumentsTab, bool>(nameof(ShowUploadButton), true);

    public static readonly StyledProperty<string> EmptyTitleProperty =
        AvaloniaProperty.Register<DocumentsTab, string>(nameof(EmptyTitle), "Sin documentos");

    public static readonly StyledProperty<string> EmptyMessageProperty =
        AvaloniaProperty.Register<DocumentsTab, string>(nameof(EmptyMessage), "Aún no hay documentos adjuntos.");

    public IEnumerable? Documents
    {
        get => GetValue(DocumentsProperty);
        set => SetValue(DocumentsProperty, value);
    }

    public IDataTemplate? DocumentTemplate
    {
        get => GetValue(DocumentTemplateProperty);
        set => SetValue(DocumentTemplateProperty, value);
    }

    public ICommand? UploadCommand
    {
        get => GetValue(UploadCommandProperty);
        set => SetValue(UploadCommandProperty, value);
    }

    public string UploadButtonText
    {
        get => GetValue(UploadButtonTextProperty);
        set => SetValue(UploadButtonTextProperty, value);
    }

    public bool ShowUploadButton
    {
        get => GetValue(ShowUploadButtonProperty);
        set => SetValue(ShowUploadButtonProperty, value);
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

    public DocumentsTab()
    {
        InitializeComponent();
        UpdateEmptyVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DocumentsProperty)
        {
            UpdateEmptyVisibility();
        }
    }

    private void UpdateEmptyVisibility()
    {
        var empty = this.FindControl<Controls.Primitives.EmptyState>("EmptyPanel");
        if (empty is not null)
        {
            empty.IsVisible = !NotesTab.HasAnyItems(Documents);
        }
    }
}
