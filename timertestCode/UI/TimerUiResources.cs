using Godot;
using MegaCrit.Sts2.Core.Assets;

namespace timertest.timertestCode.UI;

public static class TimerUiResources
{
    private const string RegularFontPath = "res://themes/kreon_regular_shared.tres";
    private const string BoldFontPath = "res://themes/kreon_bold_shared.tres";

    private static readonly HashSet<string> LoggedErrors = new();

    public static Font? GetFont(bool bold)
    {
        string path = bold ? BoldFontPath : RegularFontPath;
        try
        {
            Font? cached = PreloadManager.Cache.GetAsset<Font>(path);
            if (cached != null)
            {
                return cached;
            }
        }
        catch (Exception ex)
        {
            LogOnce(path, $"Asset cache could not provide UI font {path}: {ex.Message}");
        }

        try
        {
            if (ResourceLoader.Exists(path))
            {
                return ResourceLoader.Load<Font>(path);
            }
        }
        catch (Exception ex)
        {
            LogOnce(path, $"Could not load UI font {path}: {ex.Message}");
        }

        LogOnce(path, $"UI font not found: {path}");
        return null;
    }

    private static void LogOnce(string key, string message)
    {
        if (LoggedErrors.Add(key))
        {
            MainFile.Logger.Warn(message);
        }
    }
}
