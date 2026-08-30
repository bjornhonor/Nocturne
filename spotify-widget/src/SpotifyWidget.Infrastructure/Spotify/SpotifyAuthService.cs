using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SpotifyAPI.Web;
using SpotifyAPI.Web.Auth;
using SpotifyWidget.Core.Abstractions;
using SpotifyWidget.Core.Exceptions;
using SpotifyWidget.Core.Options;

namespace SpotifyWidget.Infrastructure.Spotify;

/// <summary>
/// Runs the OAuth Authorization Code with PKCE flow (no client secret) via a temporary loopback
/// HTTP server, and keeps a valid access token available by refreshing transparently before it expires.
/// </summary>
public sealed class SpotifyAuthService : ISpotifyAuthService
{
    private readonly SpotifyOptions _options;
    private readonly ITokenStore _tokenStore;
    private readonly ILogger<SpotifyAuthService> _logger;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    private PKCETokenResponse? _currentToken;

    public SpotifyAuthService(SpotifyOptions options, ITokenStore tokenStore, ILogger<SpotifyAuthService> logger)
    {
        _options = options;
        _tokenStore = tokenStore;
        _logger = logger;
    }

    public async Task<bool> IsAuthenticatedAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await GetAccessTokenAsync(cancellationToken);
            return true;
        }
        catch (SpotifyAuthException)
        {
            return false;
        }
    }

    public async Task LoginAsync(CancellationToken cancellationToken = default)
    {
        var redirectUri = new Uri(_options.RedirectUri);
        (string verifier, string challenge) = PKCEUtil.GenerateCodes();

        var loginRequest = new LoginRequest(redirectUri, _options.ClientId, LoginRequest.ResponseType.Code)
        {
            CodeChallengeMethod = "S256",
            CodeChallenge = challenge,
            Scope = _options.Scopes
        };

        using var server = new EmbedIOAuthServer(redirectUri, redirectUri.Port);
        await server.Start();

        var codeTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        server.AuthorizationCodeReceived += async (_, response) =>
        {
            codeTcs.TrySetResult(response.Code);
            await server.Stop();
        };
        server.ErrorReceived += async (_, error, state) =>
        {
            codeTcs.TrySetException(new SpotifyAuthException($"Spotify authorization failed: {error}"));
            await server.Stop();
        };

        _logger.LogInformation("Opening browser for Spotify login");
        OpenBrowser(loginRequest.ToUri());

        await using (cancellationToken.Register(() => codeTcs.TrySetCanceled(cancellationToken)))
        {
            string code = await codeTcs.Task;

            PKCETokenResponse tokenResponse = await new OAuthClient().RequestToken(
                new PKCETokenRequest(_options.ClientId, code, redirectUri, verifier),
                cancellationToken);

            _currentToken = tokenResponse;
            await _tokenStore.SaveRefreshTokenAsync(tokenResponse.RefreshToken, cancellationToken);
            _logger.LogInformation("Spotify login succeeded");
        }
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_currentToken is not null && !_currentToken.IsExpired)
            {
                return _currentToken.AccessToken;
            }

            string? refreshToken = _currentToken?.RefreshToken
                ?? await _tokenStore.LoadRefreshTokenAsync(cancellationToken);

            if (refreshToken is null)
            {
                throw new SpotifyAuthException("Not authenticated. Call LoginAsync first.");
            }

            try
            {
                PKCETokenResponse refreshed = await new OAuthClient().RequestToken(
                    new PKCETokenRefreshRequest(_options.ClientId, refreshToken),
                    cancellationToken);

                _currentToken = refreshed;

                if (!string.IsNullOrEmpty(refreshed.RefreshToken))
                {
                    await _tokenStore.SaveRefreshTokenAsync(refreshed.RefreshToken, cancellationToken);
                }

                return refreshed.AccessToken;
            }
            catch (APIException ex)
            {
                _logger.LogWarning(ex, "Failed to refresh Spotify token; clearing stored refresh token");
                _currentToken = null;
                await _tokenStore.ClearAsync(cancellationToken);
                throw new SpotifyAuthException("Refresh token is invalid or was revoked. Please log in again.", ex);
            }
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        _currentToken = null;
        await _tokenStore.ClearAsync(cancellationToken);
    }

    private static void OpenBrowser(Uri uri)
    {
        Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true });
    }
}
