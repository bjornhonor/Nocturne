namespace SpotifyWidget.Core.Models;

public sealed record NowPlayingInfo(
    string Title,
    string Artist,
    string Album,
    string? CoverUrl,
    bool IsPlaying,
    int ProgressMs,
    int DurationMs,
    string? DeviceName,
    bool CanSkipPrevious = true,
    bool CanSkipNext = true,
    string? TrackUri = null,
    int? VolumePercent = null);
