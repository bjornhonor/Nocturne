using System.Net;
using SpotifyAPI.Web;
using SpotifyWidget.Core.Abstractions;
using SpotifyWidget.Core.Exceptions;
using SpotifyWidget.Core.Models;

namespace SpotifyWidget.Infrastructure.Spotify;

/// <summary>
/// Thin wrapper around SpotifyAPI.Web's player endpoints. Builds a fresh <see cref="SpotifyClient"/>
/// per call from the current access token — simple and correct for a low-frequency polling app;
/// avoids threading a stateful authenticated client across calls.
/// </summary>
public sealed class SpotifyPlayerService : ISpotifyPlayerService
{
    private readonly ISpotifyAuthService _authService;

    public SpotifyPlayerService(ISpotifyAuthService authService)
    {
        _authService = authService;
    }

    public async Task<NowPlayingInfo?> GetCurrentlyPlayingAsync(CancellationToken cancellationToken = default)
    {
        ISpotifyClient client = await GetClientAsync(cancellationToken);
        CurrentlyPlayingContext? playback = await client.Player.GetCurrentPlayback(cancellationToken);

        return playback?.Item is null ? null : MapToNowPlayingInfo(playback);
    }

    public Task PauseAsync(CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(client => client.Player.PausePlayback(cancellationToken), cancellationToken);

    public Task ResumeAsync(CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(client => client.Player.ResumePlayback(cancellationToken), cancellationToken);

    public Task SkipNextAsync(CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(client => client.Player.SkipNext(cancellationToken), cancellationToken);

    public Task SkipPreviousAsync(CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(client => client.Player.SkipPrevious(cancellationToken), cancellationToken);

    public Task SetVolumeAsync(int volumePercent, CancellationToken cancellationToken = default) =>
        ExecuteCommandAsync(
            client => client.Player.SetVolume(new PlayerVolumeRequest(Math.Clamp(volumePercent, 0, 100)), cancellationToken),
            cancellationToken);

    private async Task<ISpotifyClient> GetClientAsync(CancellationToken cancellationToken)
    {
        string accessToken = await _authService.GetAccessTokenAsync(cancellationToken);
        return new SpotifyClient(accessToken, "Bearer");
    }

    private async Task ExecuteCommandAsync(Func<ISpotifyClient, Task<bool>> command, CancellationToken cancellationToken)
    {
        ISpotifyClient client = await GetClientAsync(cancellationToken);
        try
        {
            await command(client);
        }
        catch (APIException ex) when (ex.Response?.StatusCode == HttpStatusCode.NotFound)
        {
            throw new NoActiveDeviceException();
        }
        catch (APIException ex) when (ex.Response?.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new PlaybackRestrictedException();
        }
    }

    private static NowPlayingInfo MapToNowPlayingInfo(CurrentlyPlayingContext playback)
    {
        Dictionary<string, bool>? disallows = playback.Actions?.Disallows;
        bool canSkipPrevious = !(disallows?.GetValueOrDefault("skipping_prev") ?? false);
        bool canSkipNext = !(disallows?.GetValueOrDefault("skipping_next") ?? false);

        if (playback.Item is FullTrack track)
        {
            string coverUrl = track.Album.Images
                .OrderByDescending(image => image.Width)
                .Select(image => image.Url)
                .FirstOrDefault() ?? string.Empty;

            return new NowPlayingInfo(
                Title: track.Name,
                Artist: string.Join(", ", track.Artists.Select(artist => artist.Name)),
                Album: track.Album.Name,
                CoverUrl: string.IsNullOrEmpty(coverUrl) ? null : coverUrl,
                IsPlaying: playback.IsPlaying,
                ProgressMs: playback.ProgressMs,
                DurationMs: track.DurationMs,
                DeviceName: playback.Device?.Name,
                CanSkipPrevious: canSkipPrevious,
                CanSkipNext: canSkipNext,
                TrackUri: track.Uri,
                VolumePercent: playback.Device?.VolumePercent);
        }

        // Podcast episode or other playable type — out of scope for v1, surface minimal info.
        return new NowPlayingInfo(
            Title: "Unknown",
            Artist: string.Empty,
            Album: string.Empty,
            CoverUrl: null,
            IsPlaying: playback.IsPlaying,
            ProgressMs: playback.ProgressMs,
            DurationMs: 0,
            DeviceName: playback.Device?.Name,
            CanSkipPrevious: canSkipPrevious,
            CanSkipNext: canSkipNext,
            VolumePercent: playback.Device?.VolumePercent);
    }
}
