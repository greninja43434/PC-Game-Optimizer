using System.Drawing.Drawing2D;

namespace GameOptimizer.UI;

/// <summary>Dark palette, fonts and drawing helpers shared by every screen.</summary>
internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(0x0D, 0x10, 0x16);
    public static readonly Color Surface = Color.FromArgb(0x15, 0x19, 0x22);
    public static readonly Color SurfaceAlt = Color.FromArgb(0x1B, 0x20, 0x2B);
    public static readonly Color SurfaceHover = Color.FromArgb(0x22, 0x29, 0x36);
    public static readonly Color RowAlt = Color.FromArgb(0x18, 0x1D, 0x27);
    public static readonly Color Header = Color.FromArgb(0x12, 0x16, 0x1E);
    public static readonly Color Input = Color.FromArgb(0x10, 0x14, 0x1C);
    public static readonly Color LogBack = Color.FromArgb(0x0A, 0x0D, 0x12);
    public static readonly Color Border = Color.FromArgb(0x25, 0x2D, 0x3B);
    public static readonly Color BorderSoft = Color.FromArgb(0x1E, 0x24, 0x30);

    public static readonly Color Text = Color.FromArgb(0xF2, 0xF5, 0xFA);
    public static readonly Color TextSecondary = Color.FromArgb(0xA4, 0xAE, 0xC0);
    public static readonly Color TextMuted = Color.FromArgb(0x70, 0x7C, 0x92);

    public static readonly Color Accent = Color.FromArgb(0x4C, 0x8D, 0xFF);
    public static readonly Color AccentHover = Color.FromArgb(0x6A, 0xA1, 0xFF);
    public static readonly Color AccentPressed = Color.FromArgb(0x3B, 0x78, 0xE8);
    public static readonly Color AccentSoft = Color.FromArgb(0x1B, 0x2B, 0x4A);

    public static readonly Color Success = Color.FromArgb(0x3A, 0xD5, 0x9B);
    public static readonly Color SuccessDark = Color.FromArgb(0x1E, 0x8E, 0x66);
    public static readonly Color SuccessSoft = Color.FromArgb(0x13, 0x33, 0x2A);

    public static readonly Color Warning = Color.FromArgb(0xF2, 0xB8, 0x4B);
    public static readonly Color WarningSoft = Color.FromArgb(0x33, 0x2B, 0x18);
    public static readonly Color WarningBorder = Color.FromArgb(0x5E, 0x4C, 0x24);

    public static readonly Color Danger = Color.FromArgb(0xF2, 0x6D, 0x6D);

    public static readonly Font Base = new("Segoe UI", 9f);
    public static readonly Font Small = new("Segoe UI", 8.25f);
    public static readonly Font SemiBold = Semibold(9f);
    public static readonly Font SemiBoldSmall = Semibold(8.25f);
    public static readonly Font Title = Semibold(15f);
    public static readonly Font Heading = Semibold(11.5f);
    public static readonly Font Button = Semibold(9f);
    public static readonly Font ButtonBig = Semibold(10.5f);
    public static readonly Font Section = Semibold(7.75f);
    public static readonly Font StatValue = Semibold(12.5f);
    public static readonly Font StatLabel = Semibold(7.5f);
    public static readonly Font Mono = new("Consolas", 9f);

    /// <summary>Monospace digits so RAM and CPU columns line up vertically.</summary>
    public static readonly Font Number = new("Consolas", 8.75f);

    private static Font Semibold(float size)
    {
        try
        {
            var font = new Font("Segoe UI Semibold", size, FontStyle.Regular, GraphicsUnit.Point);
            if (string.Equals(font.Name, "Segoe UI Semibold", StringComparison.OrdinalIgnoreCase))
            {
                return font;
            }

            font.Dispose();
        }
        catch
        {
            // Fall through to the bold variant of Segoe UI.
        }

        return new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Point);
    }

    public static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return path;
        }

        if (r <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }

        var d = r * 2f;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static string FormatMemoryResult(Core.MemoryCleanResult result)
    {
        if (result.BeforeFreeMb <= 0 && result.AfterFreeMb <= 0)
        {
            return "Free RAM could not be read.";
        }

        var sign = result.FreedMb >= 0 ? "+" : string.Empty;
        return $"Free RAM {result.BeforeFreeMb:N0} MB \u2192 {result.AfterFreeMb:N0} MB ({sign}{result.FreedMb:N0} MB)";
    }
}
