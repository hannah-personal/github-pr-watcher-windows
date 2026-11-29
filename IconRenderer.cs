using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace PrTray;

// Draws the system tray icon and the optional PR counter label
public static class IconRenderer
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon CreateIcon(Color color, string? label = null, int? size = null)
    {
        using var bitmap = DrawBitmap(color, label, size ?? SystemInformation.SmallIconSize.Width);
        return Icon.FromHandle(bitmap.GetHicon());
    }

    public static Bitmap DrawBitmap(Color color, string? label, int size)
    {
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        // We fill edge to edge: the tray icon is small, so want to use every pixel
        using (var brush = new SolidBrush(color))
            g.FillEllipse(brush, 0, 0, size, size);

        if (!string.IsNullOrEmpty(label))
            DrawLabel(g, label, size);

        return bitmap;
    }

    public static void Destroy(Icon? icon)
    {
        if (icon == null)
            return;
        var handle = icon.Handle;
        icon.Dispose();
        DestroyIcon(handle);
    }

    private static void DrawLabel(Graphics g, string label, int size)
    {
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        // Longer labels get a smaller font so they still fit inside the circle
        float fontPixels = label.Length switch
        {
            1 => size * 0.62f,
            2 => size * 0.5f,
            _ => size * 0.38f,
        };
        using var font = new Font("Segoe UI", fontPixels, FontStyle.Bold, GraphicsUnit.Pixel);
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        // One extra pixel of height nudges the text down so it looks centered
        g.DrawString(label, font, Brushes.White, new RectangleF(0, 0, size, size + 1), centered);
    }
}
