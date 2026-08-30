using System.Security.Cryptography;
using System.Text;
using SpotifyWidget.Core.Abstractions;

namespace SpotifyWidget.Infrastructure.Caching;

/// <summary>
/// Caches album cover images on disk keyed by a hash of their URL (stable per album), avoiding
/// re-downloading the same image on every polling cycle.
/// </summary>
public sealed class DiskImageCache : IImageCache
{
    private readonly string _cacheDirectory;
    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _downloadLock = new(1, 1);

    public DiskImageCache(HttpClient httpClient, string? appDataDirectory = null)
    {
        _httpClient = httpClient;
        _cacheDirectory = Path.Combine(appDataDirectory ?? AppPaths.DefaultAppDataDirectory, "cache", "covers");
    }

    public async Task<string> GetLocalPathAsync(string imageUrl, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_cacheDirectory);

        string fileName = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(imageUrl))) + ".jpg";
        string localPath = Path.Combine(_cacheDirectory, fileName);

        if (File.Exists(localPath))
        {
            return localPath;
        }

        // Avoid two concurrent polls downloading the same not-yet-cached cover in parallel.
        await _downloadLock.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(localPath))
            {
                return localPath;
            }

            byte[] bytes = await _httpClient.GetByteArrayAsync(imageUrl, cancellationToken);
            await File.WriteAllBytesAsync(localPath, bytes, cancellationToken);
            return localPath;
        }
        finally
        {
            _downloadLock.Release();
        }
    }
}
