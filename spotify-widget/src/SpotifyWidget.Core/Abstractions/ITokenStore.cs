namespace SpotifyWidget.Core.Abstractions;

/// <summary>Persists the Spotify refresh token encrypted at rest (DPAPI on Windows).</summary>
public interface ITokenStore
{
    Task SaveRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>Returns null if no token is stored or it could not be decrypted.</summary>
    Task<string?> LoadRefreshTokenAsync(CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);
}
