using Avalonia;
using Avalonia.Controls;
namespace SICAFIN.Desktop.Controls.Dialogs;
/// <summary>Dos campos en paralelo; se apilan cuando el ancho útil es inferior a 440 px.</summary>
public sealed class DialogFieldGrid : Grid
{
    private bool? _compact;
    public DialogFieldGrid()
    {
        ColumnDefinitions = new ColumnDefinitions("*,*");
        ColumnSpacing = 20;
        RowSpacing = 18;
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != BoundsProperty) return;
        var compact = Bounds.Width < 440;
        if (_compact == compact) return;
        _compact = compact;
        ColumnDefinitions = new ColumnDefinitions(compact ? "*" : "*,*");
        RowDefinitions = new RowDefinitions(compact ? "Auto,Auto" : "Auto");
        for (var i = 0; i < Children.Count; i++)
        {
            SetColumn(Children[i], compact ? 0 : i % 2);
            SetRow(Children[i], compact ? i : i / 2);
        }
    }
}
