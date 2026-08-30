namespace SpotifyWidget.Core.Options;

public sealed class SpotifyOptions
{
    public const string SectionName = "Spotify";

    public required string ClientId { get; set; }
    public required string RedirectUri { get; set; }
    public string[] Scopes { get; set; } =
    [
        "user-read-playback-state",
        "user-modify-playback-state",
        "user-read-currently-playing"
    ];
    public int PollingIntervalSeconds { get; set; } = 3;
}
