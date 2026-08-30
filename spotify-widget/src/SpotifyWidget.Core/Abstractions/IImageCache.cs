namespace SpotifyWidget.Core.Abstractions;

/// <summary>Caches remote images (album covers) to disk keyed by URL hash, avoiding re-downloads on every poll.</summary>
public interface IImageCache
{
    /// <summary>Returns the local file path for the cached image, downloading it first if not already cached.</summary>
    Task<string> GetLocalPathAsync(string imageUrl, CancellationToken cancellationToken = default);
}
