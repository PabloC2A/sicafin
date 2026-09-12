using System;
using Avalonia.Media;

namespace SICAFIN.Desktop.Services;

public static class ThemePalette
{
    public const string DefaultPrimary = "#1B4965";
    public const string DefaultSecondary = "#5DC1B9";

    public static void ApplyBrandColors(string? primaryHex, string? secondaryHex)
    {
        var primary = NormalizeOrDefault(primaryHex, DefaultPrimary);
        var secondary = NormalizeOrDefault(secondaryHex, DefaultSecondary);

        ApplyColor("PrimaryColor", primary);
        ApplyColor("SecondaryColor", secondary);
        ApplyColor("PrimaryActionColor", primary);
        ApplyColor("PrimaryActionForegroundColor", GetContrastHex(primary));
        ApplyColor("SidebarBackgroundColor", primary);
        ApplyColor("SidebarForegroundColor", GetContrastHex(primary));
        ApplyColor("SidebarAccentColor", secondary);
        ApplyColor("ShellFooterBackgroundColor", primary);
        ApplyColor("ShellFooterForegroundColor", GetContrastHex(primary));
        ApplyColor("FocusBorderColor", secondary);
        ApplyColor("SecondaryHoverColor", AdjustBrightness(secondary, -0.08));
        ApplyColor("SecondaryPressedColor", AdjustBrightness(secondary, -0.16));
        ApplyColor("SecondarySurfaceColor", MixWithWhite(secondary, 0.86));
        ApplyColor("SidebarSubtextColor", GetSubtleOverlayHex(primary));
        ApplyColor("SidebarSeparatorColor", GetOverlayHex(primary, 0.20));
        ApplyColor("SidebarHoverColor", GetOverlayHex(primary, 0.13));
        ApplyColor("SidebarPressedColor", GetOverlayHex(primary, 0.20));
    }

    public static SolidColorBrush CreateBrushOrTransparent(string? hex)
    {
        return TryParseColor(hex, out var color)
            ? new SolidColorBrush(color)
            : new SolidColorBrush(Colors.Transparent);
    }

    public static bool IsValidHex(string? hex)
    {
        return TryParseColor(hex, out _);
    }

    public static string? NormalizeOrNull(string? hex)
    {
        return TryParseColor(hex, out var color)
            ? $"#{color.R:X2}{color.G:X2}{color.B:X2}"
            : null;
    }

    public static string NormalizeOrDefault(string? hex, string fallback)
    {
        return NormalizeOrNull(hex) ?? fallback;
    }

    private static void ApplyColor(string resourceKey, string hex)
    {
        if (!TryParseColor(hex, out var color))
        {
            return;
        }

        if (global::Avalonia.Application.Current?.Resources.TryGetResource(resourceKey, null, out var resource) == true &&
            resource is SolidColorBrush brush)
        {
            brush.Color = color;
        }
    }

    private static bool TryParseColor(string? hex, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        var value = hex.Trim();
        if (value.Length == 6)
        {
            value = "#" + value;
        }

        if (value.Length != 7 || value[0] != '#')
        {
            return false;
        }

        try
        {
            color = Color.Parse(value);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string GetContrastHex(string hex)
    {
        if (!TryParseColor(hex, out var color))
        {
            return "#FFFFFF";
        }

        var luminance = ((0.299 * color.R) + (0.587 * color.G) + (0.114 * color.B)) / 255d;
        return luminance > 0.58 ? "#123042" : "#FFFFFF";
    }

    private static string GetOverlayHex(string hex, double opacity)
    {
        if (!TryParseColor(hex, out var color))
        {
            return "#33FFFFFF";
        }

        var overlay = GetContrastHex(hex) == "#FFFFFF" ? Colors.White : Color.Parse("#123042");
        var alpha = Math.Clamp((int)Math.Round(opacity * 255), 0, 255);
        return $"#{alpha:X2}{overlay.R:X2}{overlay.G:X2}{overlay.B:X2}";
    }

    private static string GetSubtleOverlayHex(string hex)
    {
        return GetContrastHex(hex) == "#FFFFFF" ? "#99FFFFFF" : "#99123042";
    }

    private static string AdjustBrightness(string hex, double delta)
    {
        if (!TryParseColor(hex, out var color))
        {
            return hex;
        }

        var factor = 1d + delta;
        return $"#{Clamp(color.R * factor):X2}{Clamp(color.G * factor):X2}{Clamp(color.B * factor):X2}";
    }

    private static string MixWithWhite(string hex, double whiteAmount)
    {
        if (!TryParseColor(hex, out var color))
        {
            return "#EAF5F4";
        }

        var keep = 1d - whiteAmount;
        return $"#{Clamp((color.R * keep) + (255 * whiteAmount)):X2}{Clamp((color.G * keep) + (255 * whiteAmount)):X2}{Clamp((color.B * keep) + (255 * whiteAmount)):X2}";
    }

    private static int Clamp(double value)
    {
        return Math.Clamp((int)Math.Round(value), 0, 255);
    }
}
