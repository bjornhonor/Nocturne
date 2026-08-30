using SpotifyWidget.Core.Models;

namespace SpotifyWidget.Core.Abstractions;

/// <summary>Persists non-sensitive user preferences (window position, opacity, etc.) as plain JSON.</summary>
public interface IAppConfigStore
{
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
