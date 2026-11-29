namespace PrTray;

// Decides the icon colour for the users PR count
public static class ColorScale
{
    public static readonly Color ErrorColor = Color.FromArgb(0x8C, 0x95, 0x9F); // light gray

    public static Color ForCount(int count, Settings settings)
    {
        var low = ParseHex(settings.LowColor, Color.Green);
        var middle = ParseHex(settings.MiddleColor, Color.Orange);
        var high = ParseHex(settings.HighColor, Color.Red);

        int lowAt = settings.LowThreshold;
        // Guard against a hand-edited file with high <= low
        int highAt = Math.Max(settings.HighThreshold, lowAt + 1); 

        if (count <= lowAt) return low;
        if (count >= highAt) return high;

        double progress = (double)(count - lowAt) / (highAt - lowAt);
        return progress < 0.5
            ? Blend(low, middle, progress * 2)
            : Blend(middle, high, (progress - 0.5) * 2);
    }

    public static Color ParseHex(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return fallback;
        try { return ColorTranslator.FromHtml(hex); }
        catch { return fallback; }
    }

    public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    // Linear RGB blend between a range
    private static Color Blend(Color from, Color to, double amount) => Color.FromArgb(
        (int)Math.Round(from.R + (to.R - from.R) * amount),
        (int)Math.Round(from.G + (to.G - from.G) * amount),
        (int)Math.Round(from.B + (to.B - from.B) * amount));
}
