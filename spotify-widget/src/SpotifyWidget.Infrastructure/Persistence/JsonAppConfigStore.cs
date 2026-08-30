using System.Text.Json;
using SpotifyWidget.Core.Abstractions;
using SpotifyWidget.Core.Models;

namespace SpotifyWidget.Infrastructure.Persistence;

/// <summary>Persists non-sensitive user preferences as plain JSON in %LOCALAPPDATA%\SpotifyWidget\settings.json.</summary>
public sealed class JsonAppConfigStore : IAppConfigStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly string _filePath;

    public JsonAppConfigStore(string? appDataDirectory = null)
    {
        _filePath = Path.Combine(appDataDirectory ?? AppPaths.DefaultAppDataDirectory, "settings.json");
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath))
        {
            return new AppSettings();
        }

        try
        {
            await using FileStream stream = File.OpenRead(_filePath);
            AppSettings? settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, SerializerOptions, cancellationToken);
            return settings ?? new AppSettings();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);

        await using FileStream stream = File.Create(_filePath);
        await JsonSerializer.SerializeAsync(stream, settings, SerializerOptions, cancellationToken);
    }
}
