using SpotifyWidget.Core.Models;

namespace SpotifyWidget.Core.Abstractions;

/// <summary>
/// Thin wrapper around the Spotify Web API player endpoints. Isolated behind this interface so the
/// underlying HTTP client/library (currently SpotifyAPI.Web) can be swapped without touching callers.
/// </summary>
public interface ISpotifyPlayerService
{
    /// <summary>Returns the currently playing track, or null if nothing is playing (API returned 204).</summary>
    Task<NowPlayingInfo?> GetCurrentlyPlayingAsync(CancellationToken cancellationToken = default);

    /// <summary>Throws <see cref="Core.Exceptions.NoActiveDeviceException"/> if no device is active.</summary>
    Task PauseAsync(CancellationToken cancellationToken = default);

    Task ResumeAsync(CancellationToken cancellationToken = default);

    Task SkipNextAsync(CancellationToken cancellationToken = default);

    Task SkipPreviousAsync(CancellationToken cancellationToken = default);

    /// <summary>Sets playback volume (0-100) on the active device.</summary>
    Task SetVolumeAsync(int volumePercent, CancellationToken cancellationToken = default);
}
