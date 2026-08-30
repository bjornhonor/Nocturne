namespace SpotifyWidget.Core.Exceptions;

/// <summary>
/// Thrown when Spotify rejects a playback command because it isn't allowed in the current context
/// (e.g. "skip previous" on an algorithmic Radio/Mix queue with no real previous track).
/// </summary>
public sealed class PlaybackRestrictedException : Exception
{
    public PlaybackRestrictedException()
        : base("Spotify does not allow this action in the current playback context.")
    {
    }
}
