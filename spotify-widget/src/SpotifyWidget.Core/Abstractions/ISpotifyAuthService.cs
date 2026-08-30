namespace SpotifyWidget.Core.Abstractions;

/// <summary>
/// Owns the OAuth PKCE login flow and exposes an always-fresh access token to callers.
/// Implementations are responsible for transparent refresh and for persisting/loading the refresh token.
/// </summary>
public interface ISpotifyAuthService
{
    /// <summary>True if a refresh token is stored and was successfully validated/refreshed.</summary>
    Task<bool> IsAuthenticatedAsync(CancellationToken cancellationToken = default);

    /// <summary>Runs the interactive PKCE login flow (opens the browser, waits for the loopback callback).</summary>
    Task LoginAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns a valid access token, refreshing it first if needed. Throws <see cref="Core.Exceptions.SpotifyAuthException"/> if not authenticated or refresh fails.</summary>
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default);

    /// <summary>Clears the stored refresh token, forcing a new login next time.</summary>
    Task LogoutAsync(CancellationToken cancellationToken = default);
}
