namespace KwartoTV.App.Services;

public static class AppPaths
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KwartoTV");
    public static string Settings => Path.Combine(Root, "settings.json");
    public static string Devices => Path.Combine(Root, "devices.json");
    public static string Health => Path.Combine(Root, "health.json");
    public static string PlaylistCache => Path.Combine(Root, "playlists.cache.json");
    public static string GuideCache(int index) => Path.Combine(Root, "guides", $"guide{index}.xml");
    public static string PastedPlaylists => Path.Combine(Root, "playlists");
    public static string PinoyLivePlaylist => Path.Combine(PastedPlaylists, KwartoTV.Core.PinoyLive.FileName);
    public static string TypingHistory => Path.Combine(Root, "typing-history.json");
    public static string Log => Path.Combine(Root, "log.txt");
    public static string Profile(string name) => Path.Combine(Root, "profiles", name);

    public static void Ensure() => Directory.CreateDirectory(Root);

    private static readonly object LogGate = new();

    /// <summary>Adds a line to the log. One at a time: two writers at once (the channel check runs 8) lost lines.</summary>
    public static void LogLine(string text)
    {
        lock (LogGate)
        {
            try { File.AppendAllText(Log, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}"); } catch { }
        }
    }
}
