namespace SpotifyWidget.Infrastructure;

internal static class AppPaths
{
    public static string DefaultAppDataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SpotifyWidget");
}
