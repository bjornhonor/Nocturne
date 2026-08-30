using SpotifyWidget.Core.Models;

namespace SpotifyWidget.Core.Abstractions;

/// <summary>Polls <see cref="ISpotifyPlayerService"/> on a timer and raises <see cref="NowPlayingChanged"/> on every cycle.</summary>
public interface INowPlayingWatcher
{
    event EventHandler<NowPlayingUpdate>? NowPlayingChanged;

    void Start();

    void Stop();

    /// <summary>Triggers an out-of-band poll immediately (e.g. right after sending a playback command).</summary>
    Task ForcePollAsync(CancellationToken cancellationToken = default);
}
