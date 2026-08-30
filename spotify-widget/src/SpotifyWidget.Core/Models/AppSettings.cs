namespace SpotifyWidget.Core.Models;

public sealed class AppSettings
{
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double Opacity { get; set; } = 0.85;
    public bool StartWithWindows { get; set; }
    public string Theme { get; set; } = "grey";
}
