namespace GameOptimizer.UI;

/// <summary>Loads the embedded app icon and logo.</summary>
internal static class AppResources
{
    private static Icon? _icon;
    private static Bitmap? _logo;
    private static Stream? _iconStream;
    private static bool _loaded;

    public static Icon AppIcon
    {
        get
        {
            EnsureLoaded();
            return _icon ?? SystemIcons.Application;
        }
    }

    public static Bitmap? Logo
    {
        get
        {
            EnsureLoaded();
            return _logo;
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        try
        {
            var assembly = typeof(AppResources).Assembly;
            _iconStream = assembly.GetManifestResourceStream("GameOptimizer.app.ico");
            if (_iconStream != null)
            {
                _icon = new Icon(_iconStream, new Size(32, 32));
            }
        }
        catch
        {
            _icon = null;
        }

        try
        {
            using var stream = typeof(AppResources).Assembly.GetManifestResourceStream("GameOptimizer.app.png");
            if (stream != null)
            {
                using var image = Image.FromStream(stream);
                _logo = new Bitmap(image);
            }
        }
        catch
        {
            _logo = null;
        }
    }
}
