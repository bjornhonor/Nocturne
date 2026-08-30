using Microsoft.Extensions.Logging;
using SpotifyAPI.Web;
using SpotifyWidget.Core.Abstractions;
using SpotifyWidget.Core.Exceptions;
using SpotifyWidget.Core.Models;
using SpotifyWidget.Core.Options;

namespace SpotifyWidget.Infrastructure.Spotify;

/// <summary>
/// Polls <see cref="ISpotifyPlayerService"/> on a timer. Backs off on HTTP 429 (respecting
/// Retry-After) and reports disconnection (auth failure / API error) via <see cref="NowPlayingUpdate.IsConnected"/>
/// instead of throwing — callers only ever observe <see cref="NowPlayingChanged"/>.
/// </summary>
public sealed class PollingNowPlayingWatcher : INowPlayingWatcher, IDisposable
{
    private readonly ISpotifyPlayerService _playerService;
    private readonly SpotifyOptions _options;
    private readonly ILogger<PollingNowPlayingWatcher> _logger;
    private readonly SemaphoreSlim _pollGate = new(1, 1);

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;

    public event EventHandler<NowPlayingUpdate>? NowPlayingChanged;

    public PollingNowPlayingWatcher(
        ISpotifyPlayerService playerService,
        SpotifyOptions options,
        ILogger<PollingNowPlayingWatcher> logger)
    {
        _playerService = playerService;
        _options = options;
        _logger = logger;
    }

    public void Start()
    {
        if (_loopTask is not null)
        {
            return;
        }

        _loopCts = new CancellationTokenSource();
        _loopTask = RunLoopAsync(_loopCts.Token);
    }

    public void Stop()
    {
        _loopCts?.Cancel();
        _loopCts?.Dispose();
        _loopCts = null;
        _loopTask = null;
    }

    public Task ForcePollAsync(CancellationToken cancellationToken = default) => PollCycleAsync(cancellationToken);

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TimeSpan delay = await PollCycleAsync(cancellationToken);

            try
            {
                await Task.Delay(delay, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<TimeSpan> PollCycleAsync(CancellationToken cancellationToken)
    {
        // Clamp defensively: a misconfigured 0/negative interval in appsettings.json would otherwise
        // spin in a tight loop, hammering the API and starving the thread pool.
        TimeSpan defaultDelay = TimeSpan.FromSeconds(Math.Max(1, _options.PollingIntervalSeconds));

        await _pollGate.WaitAsync(cancellationToken);
        try
        {
            NowPlayingInfo? track = await _playerService.GetCurrentlyPlayingAsync(cancellationToken);
            NowPlayingChanged?.Invoke(this, new NowPlayingUpdate(track, IsConnected: true));
            return defaultDelay;
        }
        catch (APITooManyRequestsException ex)
        {
            TimeSpan backoff = ex.RetryAfter > TimeSpan.Zero ? ex.RetryAfter : TimeSpan.FromSeconds(5);
            _logger.LogWarning("Rate limited by Spotify; backing off for {Backoff}", backoff);
            return backoff;
        }
        catch (SpotifyAuthException ex)
        {
            _logger.LogWarning(ex, "Not authenticated or token refresh failed");
            NowPlayingChanged?.Invoke(this, new NowPlayingUpdate(null, IsConnected: false));
            return defaultDelay;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Polling cycle failed");
            NowPlayingChanged?.Invoke(this, new NowPlayingUpdate(null, IsConnected: false));
            return defaultDelay;
        }
        finally
        {
            _pollGate.Release();
        }
    }

    public void Dispose()
    {
        Stop();
        _pollGate.Dispose();
    }
}
