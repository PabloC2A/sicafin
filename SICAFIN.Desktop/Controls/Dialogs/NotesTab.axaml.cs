using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;

namespace SICAFIN.Desktop.Controls.Dialogs;

/// <summary>
/// Pestaña de notas (equivale a shared/tabs/entity-notes-tab de Mifos).
/// Lista genérica + caja de alta. El formato de cada nota lo define
/// el consumidor vía <see cref="NoteTemplate"/>.
/// </summary>
public partial class NotesTab : UserControl
{
    public static readonly StyledProperty<IEnumerable?> NotesProperty =
        AvaloniaProperty.Register<NotesTab, IEnumerable?>(nameof(Notes));

    public static readonly StyledProperty<IDataTemplate?> NoteTemplateProperty =
        AvaloniaProperty.Register<NotesTab, IDataTemplate?>(nameof(NoteTemplate));

    public static readonly StyledProperty<string> NewNoteTextProperty =
        AvaloniaProperty.Register<NotesTab, string>(nameof(NewNoteText), string.Empty);

    public static readonly StyledProperty<string> NewNoteWatermarkProperty =
        AvaloniaProperty.Register<NotesTab, string>(nameof(NewNoteWatermark), "Escriba una nota...");

    public static readonly StyledProperty<ICommand?> AddNoteCommandProperty =
        AvaloniaProperty.Register<NotesTab, ICommand?>(nameof(AddNoteCommand));

    public static readonly StyledProperty<string> AddButtonTextProperty =
        AvaloniaProperty.Register<NotesTab, string>(nameof(AddButtonText), "Agregar");

    public static readonly StyledProperty<string> EmptyTitleProperty =
        AvaloniaProperty.Register<NotesTab, string>(nameof(EmptyTitle), "Sin notas");

    public static readonly StyledProperty<string> EmptyMessageProperty =
        AvaloniaProperty.Register<NotesTab, string>(nameof(EmptyMessage), "Aún no hay notas registradas.");

    public static readonly StyledProperty<bool> ShowAddBoxProperty =
        AvaloniaProperty.Register<NotesTab, bool>(nameof(ShowAddBox), true);

    public IEnumerable? Notes
    {
        get => GetValue(NotesProperty);
        set => SetValue(NotesProperty, value);
    }

    public IDataTemplate? NoteTemplate
    {
        get => GetValue(NoteTemplateProperty);
        set => SetValue(NoteTemplateProperty, value);
    }

    public string NewNoteText
    {
        get => GetValue(NewNoteTextProperty);
        set => SetValue(NewNoteTextProperty, value);
    }

    public string NewNoteWatermark
    {
        get => GetValue(NewNoteWatermarkProperty);
        set => SetValue(NewNoteWatermarkProperty, value);
    }

    public ICommand? AddNoteCommand
    {
        get => GetValue(AddNoteCommandProperty);
        set => SetValue(AddNoteCommandProperty, value);
    }

    public string AddButtonText
    {
        get => GetValue(AddButtonTextProperty);
        set => SetValue(AddButtonTextProperty, value);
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

    public bool ShowAddBox
    {
        get => GetValue(ShowAddBoxProperty);
        set => SetValue(ShowAddBoxProperty, value);
    }

    public NotesTab()
    {
        InitializeComponent();
        UpdateEmptyVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NotesProperty || change.Property == ShowAddBoxProperty)
        {
            UpdateEmptyVisibility();
        }
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        var input = this.FindControl<TextBox>("NewNoteInput");
        if (input is not null)
        {
            input.KeyDown -= OnInputKeyDown;
            input.KeyDown += OnInputKeyDown;
        }
    }

    private void OnInputKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter && AddNoteCommand?.CanExecute(NewNoteText) == true)
        {
            AddNoteCommand.Execute(NewNoteText);
            e.Handled = true;
        }
    }

    private void UpdateEmptyVisibility()
    {
        var empty = this.FindControl<Controls.Primitives.EmptyState>("EmptyPanel");
        if (empty is not null)
        {
            empty.IsVisible = !HasAnyItems(Notes);
        }

        var addBox = this.FindControl<Border>("AddBox");
        if (addBox is not null)
        {
            addBox.IsVisible = ShowAddBox;
        }
    }

    internal static bool HasAnyItems(IEnumerable? items)
    {
        if (items is null)
        {
            return false;
        }

        foreach (var _ in items)
        {
            return true;
        }

        return false;
    }
}
