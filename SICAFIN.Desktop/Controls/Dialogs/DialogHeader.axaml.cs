using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
namespace SICAFIN.Desktop.Controls.Dialogs;
public sealed partial class DialogHeader : UserControl
{
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<DialogHeader, string>(nameof(Title), string.Empty);
    public static readonly StyledProperty<string> SubtitleProperty = AvaloniaProperty.Register<DialogHeader, string>(nameof(Subtitle), string.Empty);
    public static readonly StyledProperty<ICommand?> CloseCommandProperty = AvaloniaProperty.Register<DialogHeader, ICommand?>(nameof(CloseCommand));
    public static readonly StyledProperty<bool> ShowCloseProperty = AvaloniaProperty.Register<DialogHeader, bool>(nameof(ShowClose), true);
    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Subtitle { get => GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public ICommand? CloseCommand { get => GetValue(CloseCommandProperty); set => SetValue(CloseCommandProperty, value); }
    public bool ShowClose { get => GetValue(ShowCloseProperty); set => SetValue(ShowCloseProperty, value); }
    public DialogHeader() { InitializeComponent(); RefreshSubtitle(); }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SubtitleProperty) RefreshSubtitle();
    }
    private void RefreshSubtitle()
    {
        if (this.FindControl<TextBlock>("SubtitleText") is { } subtitle) subtitle.IsVisible = !string.IsNullOrWhiteSpace(Subtitle);
    }
}
