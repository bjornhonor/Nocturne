using System.Security.Cryptography;
using System.Text;
using SpotifyWidget.Core.Abstractions;

namespace SpotifyWidget.Infrastructure.Security;

/// <summary>
/// Persists the Spotify refresh token to %LOCALAPPDATA%\SpotifyWidget\token.bin, encrypted with
/// Windows DPAPI (CurrentUser scope) so only this Windows account can decrypt it.
/// </summary>
public sealed class DpapiTokenStore : ITokenStore
{
    private readonly string _filePath;

    public DpapiTokenStore(string? appDataDirectory = null)
    {
        _filePath = Path.Combine(appDataDirectory ?? AppPaths.DefaultAppDataDirectory, "token.bin");
    }

    public async Task SaveRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);

        byte[] plainBytes = Encoding.UTF8.GetBytes(refreshToken);
        byte[] encryptedBytes = ProtectedData.Protect(plainBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);

        await File.WriteAllBytesAsync(_filePath, encryptedBytes, cancellationToken);
    }

    public async Task<string?> LoadRefreshTokenAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath))
        {
            return null;
        }

        try
        {
            byte[] encryptedBytes = await File.ReadAllBytesAsync(_filePath, cancellationToken);
            byte[] plainBytes = ProtectedData.Unprotect(encryptedBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (CryptographicException)
        {
            // Token was encrypted by a different Windows user/machine, or is corrupted — treat as absent.
            return null;
        }
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }

        return Task.CompletedTask;
    }
}
