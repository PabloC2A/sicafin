using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;

namespace SICAFIN.Desktop.Controls.Layout;

public sealed partial class SetupGuide
{
    private void Position()
    {
        if (!IsVisible || positioningPending || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var width = Bounds.Width;
        var height = Bounds.Height;
        var paso = step >= 0 && step < steps.Length ? steps[step] : null;
        card.Width = Math.Max(0, Math.Min(paso is null ? 860 : 400, width - 32));
        if (paso is null || card.MaxHeight > height - 32) card.MaxHeight = Math.Max(0, height - 32);
        var hole = paso is null ? default : TargetBounds(width, height, paso.Route is not null);
        if (hole.Width <= 0 || hole.Height <= 0)
        {
            shade.Children.Clear();
            Dim(new Rect(0, 0, width, height));
            // During page layout, keep the last anchored position. Only the
            // welcome screen belongs in the center of the window.
            if (paso is not null)
            {
                card.Margin = new Thickness(
                    Math.Clamp(card.Margin.Left, 16, Math.Max(16, width - card.Width - 16)),
                    Math.Clamp(card.Margin.Top, 16, Math.Max(16, height - card.Bounds.Height - 16)), 0, 0);
                return;
            }
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.Margin = new Thickness(16);
            return;
        }

        var popupHeight = card.Bounds.Height;
        // Show the explanation above long lists, without changing page width.
        if (hole.Height > 120 && hole.Top - popupHeight - 12 < 16 && hole.Bottom + popupHeight + 12 > height - 16)
        {
            var missing = popupHeight + 28 - hole.Top;
            if (pageScroll is not null && pageScroll.Offset.Y > 0 && missing > 0)
            {
                pageScroll.Offset = new Vector(pageScroll.Offset.X, Math.Max(0, pageScroll.Offset.Y - missing));
                Dispatcher.UIThread.Post(Position, DispatcherPriority.Loaded);
                return;
            }
            if (hole.Top >= 180)
            {
                card.MaxHeight = hole.Top - 28;
                popupHeight = Math.Min(popupHeight, card.MaxHeight);
            }
            else hole = new Rect(hole.X, hole.Y, hole.Width, Math.Min(48, hole.Height));
        }
        var minimumLeft = 16d;
        if (paso?.Route is not null && pageScroll?.TranslatePoint(default, this) is { } pageOrigin
            && width - pageOrigin.X >= card.Width + 32)
            minimumLeft = Math.Max(16, pageOrigin.X + 16);
        var left = Math.Clamp(hole.Center.X - card.Width / 2, minimumLeft, Math.Max(minimumLeft, width - card.Width - 16));
        double top;
        bool above;
        if (hole.Top - popupHeight - 12 >= 16)
        {
            top = hole.Top - popupHeight - 12;
            above = true;
        }
        else if (hole.Bottom + popupHeight + 12 <= height - 16)
        {
            top = hole.Bottom + 12;
            above = false;
        }
        else
        {
            // Keep both the pointed heading and the explanation visible on
            // short windows; the explanation's body can scroll independently.
            above = hole.Top - 16 > height - hole.Bottom - 16;
            card.MaxHeight = Math.Max(0, above ? hole.Top - 28 : height - hole.Bottom - 28);
            top = above ? Math.Max(16, hole.Top - popupHeight - 12) : hole.Bottom + 12;
        }
        // Resizing can leave the previous measured height for one layout pass.
        top = Math.Clamp(top, 16, Math.Max(16, height - card.Bounds.Height - 16));
        card.HorizontalAlignment = HorizontalAlignment.Left;
        card.VerticalAlignment = VerticalAlignment.Top;
        card.Margin = new Thickness(left, top, 0, 0);

        shade.Children.Clear();
        Dim(new Rect(0, 0, width, height));
        var inset = Math.Min(24, card.Width / 2);
        var pointerX = Math.Clamp(hole.Center.X - left, inset, card.Width - inset);
        var arrow = new Polygon
        {
            Points = above
                ? new Points { new Point(0, 0), new Point(18, 0), new Point(9, 10) }
                : new Points { new Point(0, 10), new Point(18, 10), new Point(9, 0) }
        };
        arrow.Bind(Shape.FillProperty, new DynamicResourceExtension("SurfaceColor"));
        Canvas.SetLeft(arrow, left + pointerX - 9); Canvas.SetTop(arrow, above ? top + card.Bounds.Height - 1 : top - 9);
        shade.Children.Add(arrow);
    }

    private Rect TargetBounds(double width, double height, bool anclaDePantalla)
    {
        if (target is not { IsEffectivelyVisible: true } || target.TranslatePoint(default, this) is not { } point) return default;
        var rect = new Rect(point, target.Bounds.Size).Intersect(new Rect(0, 0, width, height));
        if (anclaDePantalla && pageScroll is not null && pageScroll.TranslatePoint(default, this) is { } origin)
            rect = rect.Intersect(new Rect(origin, pageScroll.Bounds.Size));
        return rect;
    }

    private void Dim(Rect rect)
    {
        if (rect.Width <= 0 || rect.Height <= 0) return;
        var border = new Border { Width = rect.Width, Height = rect.Height };
        border.Bind(Border.BackgroundProperty, new DynamicResourceExtension("OverlayScrimColor"));
        Canvas.SetLeft(border, rect.Left); Canvas.SetTop(border, rect.Top); shade.Children.Add(border);
    }
}
