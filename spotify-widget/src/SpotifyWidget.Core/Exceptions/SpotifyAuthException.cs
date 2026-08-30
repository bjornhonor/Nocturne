namespace SpotifyWidget.Core.Exceptions;

/// <summary>Thrown when authentication fails or the stored refresh token is no longer valid (e.g. revoked by the user).</summary>
public sealed class SpotifyAuthException : Exception
{
    public SpotifyAuthException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
