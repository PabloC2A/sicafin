using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace SICAFIN.Desktop.Controls.Dialogs;

/// <summary>Forms opt in to lateral presentation according to their content.</summary>
public interface IDrawerDialog
{
    bool UseDrawer { get; }
}

/// <summary>Reusable surface inside the shell's focus-trapped, dimmed overlay.</summary>
public sealed class DrawerSurface : Border, IDisposable
{
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _elapsed = new();
    private TaskCompletionSource? _completion;
    private object? _presentation;
    private bool _drawer;
    private bool _disposed;
    internal Task EntranceAnimation { get; private set; } = Task.CompletedTask;

    public DrawerSurface()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += AdvanceEntrance;
    }

    public void Configure(bool drawer, Size available, double dialogWidth = 640, object? presentation = null)
    {
        if (_disposed) return;
        // Update geometry only; motion never changes measure/arrange or captures a form.
        HorizontalAlignment = drawer ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        VerticalAlignment = drawer ? VerticalAlignment.Stretch : VerticalAlignment.Center;
        Margin = drawer ? new Thickness(0) : new Thickness(24);
        CornerRadius = drawer ? new CornerRadius(16, 0, 0, 16) : new CornerRadius(16);
        var width = double.IsFinite(available.Width) ? Math.Max(0, available.Width) : 0;
        var height = double.IsFinite(available.Height) ? Math.Max(0, available.Height) : 0;
        Width = Math.Max(0, Math.Min(drawer ? 560 : dialogWidth, width - (drawer ? 0 : 48)));
        MaxHeight = Math.Max(0, height - (drawer ? 0 : 48));
        if (ReferenceEquals(_presentation, presentation) && _drawer == drawer) return;
        ResetPresentation();
        _presentation = presentation;
        _drawer = drawer;
        if (drawer && presentation is not null)
        {
            Opacity = 0;
            _completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            EntranceAnimation = _completion.Task;
            _elapsed.Restart();
            _timer.Start();
        }
    }

    private void AdvanceEntrance(object? sender, EventArgs e)
    {
        var progress = Math.Clamp(_elapsed.Elapsed.TotalMilliseconds / 160, 0, 1);
        Opacity = 1 - Math.Pow(1 - progress, 3);
        if (progress >= 1) FinishEntrance();
    }

    private void FinishEntrance()
    {
        _timer.Stop();
        _elapsed.Reset();
        Opacity = 1;
        _completion?.TrySetResult();
        _completion = null;
    }

    public void ResetPresentation()
    {
        FinishEntrance();
        _presentation = null;
        _drawer = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ResetPresentation();
        _timer.Tick -= AdvanceEntrance;
        GC.SuppressFinalize(this);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ResetPresentation();
        base.OnDetachedFromVisualTree(e);
    }
}
