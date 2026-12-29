using System.Drawing.Drawing2D;

namespace GameOptimizer.UI;

/// <summary>Dark palette, fonts and drawing helpers shared by every screen. Green accent, deep green-black background.</summary>
internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(0x0B, 0x0F, 0x0D);
    public static readonly Color Sidebar = Color.FromArgb(0x0F, 0x14, 0x12);
    public static readonly Color Surface = Color.FromArgb(0x14, 0x1A, 0x17);
    public static readonly Color SurfaceAlt = Color.FromArgb(0x1B, 0x23, 0x20);
    public static readonly Color SurfaceHover = Color.FromArgb(0x23, 0x2D, 0x29);
    public static readonly Color RowAlt = Color.FromArgb(0x17, 0x1E, 0x1B);
    public static readonly Color Header = Color.FromArgb(0x0F, 0x14, 0x12);
    public static readonly Color Input = Color.FromArgb(0x0D, 0x13, 0x10);
    public static readonly Color LogBack = Color.FromArgb(0x08, 0x0B, 0x09);
    public static readonly Color Border = Color.FromArgb(0x26, 0x33, 0x2E);
    public static readonly Color BorderSoft = Color.FromArgb(0x1C, 0x26, 0x22);

    public static readonly Color Text = Color.FromArgb(0xF2, 0xF7, 0xF4);
    public static readonly Color TextSecondary = Color.FromArgb(0xA7, 0xB8, 0xB0);
    public static readonly Color TextMuted = Color.FromArgb(0x6F, 0x84, 0x7B);

    public static readonly Color Accent = Color.FromArgb(0x3D, 0xDC, 0x84);
    public static readonly Color AccentHover = Color.FromArgb(0x5C, 0xEA, 0x9B);
    public static readonly Color AccentPressed = Color.FromArgb(0x2F, 0xC4, 0x72);
    public static readonly Color AccentSoft = Color.FromArgb(0x14, 0x34, 0x26);
    public static readonly Color AccentText = Color.FromArgb(0x06, 0x1A, 0x0F);

    public static readonly Color Success = Color.FromArgb(0x3D, 0xDC, 0x84);
    public static readonly Color SuccessDark = Color.FromArgb(0x1F, 0x7A, 0x54);
    public static readonly Color SuccessSoft = Color.FromArgb(0x12, 0x3B, 0x2A);

    public static readonly Color Warning = Color.FromArgb(0xF2, 0xB8, 0x4B);
    public static readonly Color WarningSoft = Color.FromArgb(0x33, 0x2B, 0x18);
    public static readonly Color WarningBorder = Color.FromArgb(0x5E, 0x4C, 0x24);

    public static readonly Color Danger = Color.FromArgb(0xF2, 0x6D, 0x6D);

    public static readonly Font Base = new("Segoe UI", 9f);
    public static readonly Font Small = new("Segoe UI", 8.25f);
    public static readonly Font SemiBold = Semibold(9f);
    public static readonly Font SemiBoldSmall = Semibold(8.25f);
    public static readonly Font Title = Semibold(15f);
    public static readonly Font PageTitle = Semibold(19f);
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
