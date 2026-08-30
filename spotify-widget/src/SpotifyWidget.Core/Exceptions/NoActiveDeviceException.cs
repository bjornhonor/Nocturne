namespace SpotifyWidget.Core.Exceptions;

/// <summary>Thrown when a playback command is sent but no Spotify Connect device is currently active.</summary>
public sealed class NoActiveDeviceException : Exception
{
    public NoActiveDeviceException()
        : base("No active Spotify Connect device found.")
    {
    }
}
