using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace SICAFIN.Desktop.Controls.Dialogs;

/// <summary>Forms opt in to lateral presentation according to their content.</summary>
public interface IDrawerDialog
{
    bool UseDrawer { get; }
}

/// <summary>Reusable surface inside the shell's focus-trapped, dimmed overlay.</summary>
public sealed class DrawerSurface : Border, IDisposable
{
    internal Task EntranceAnimation { get; private set; } = Task.CompletedTask;
    private object? _presentation;
    private CancellationTokenSource? _entrance;

    public void Configure(bool drawer, Size available, double dialogWidth = 640, object? presentation = null)
    {
        HorizontalAlignment = drawer ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        VerticalAlignment = drawer ? VerticalAlignment.Stretch : VerticalAlignment.Center;
        Margin = drawer ? new Thickness(16, 8, 8, 8) : new Thickness(24);
        CornerRadius = new CornerRadius(16);
        Width = Math.Max(0, Math.Min(drawer ? 560 : dialogWidth, available.Width - (drawer ? 24 : 48)));
        MaxHeight = Math.Max(0, available.Height - (drawer ? 16 : 48));
        if (ReferenceEquals(_presentation, presentation)) return;
        ResetPresentation();
        _presentation = presentation;
        if (drawer && presentation is not null)
        {
            _entrance = new CancellationTokenSource();
            EntranceAnimation = AnimateEntranceAsync(_entrance.Token);
        }
    }

    public void ResetPresentation()
    {
        _entrance?.Cancel();
        _entrance?.Dispose();
        _entrance = null;
        _presentation = null;
    }

    public void Dispose()
    {
        ResetPresentation();
        GC.SuppressFinalize(this);
    }

    private async Task AnimateEntranceAsync(CancellationToken ct)
    {
        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(180),
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(TranslateTransform.XProperty, 28d), new Setter(OpacityProperty, 0d) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(TranslateTransform.XProperty, 0d), new Setter(OpacityProperty, 1d) } }
            }
        };
        try { await animation.RunAsync(this, ct); }
        catch (OperationCanceledException) { /* Closed or replaced before entry finished. */ }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ResetPresentation();
        base.OnDetachedFromVisualTree(e);
    }
}
