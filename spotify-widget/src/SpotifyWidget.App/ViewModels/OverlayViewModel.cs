using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SpotifyWidget.App.Services;
using SpotifyWidget.App.Theming;
using SpotifyWidget.Core.Abstractions;
using SpotifyWidget.Core.Exceptions;
using SpotifyWidget.Core.Models;

namespace SpotifyWidget.App.ViewModels;

public sealed partial class OverlayViewModel : ObservableObject, IDisposable
{
    private const double WindowWidth = 340;
    private const double WindowHeight = 180;
    private const double ScreenEdgeMargin = 24;
    private static readonly TimeSpan ArmWindow = TimeSpan.FromSeconds(2.5);

    private readonly ISpotifyAuthService _authService;
    private readonly ISpotifyPlayerService _playerService;
    private readonly INowPlayingWatcher _watcher;
    private readonly IImageCache _imageCache;
    private readonly IAppConfigStore _configStore;
    private readonly StartupRegistrationService _startupRegistrationService;
    private readonly ILogger<OverlayViewModel> _logger;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _progressTimer;
    private readonly DispatcherTimer _armResetTimer;
    private readonly DispatcherTimer _volumePushTimer;

    private bool _isApplyingLoadedSettings;
    private bool _isSyncingVolume;
    private int _lastKnownProgressMs;
    private int _lastKnownDurationMs;
    private DateTime _lastSyncUtc;
    private string? _lastTrackUri;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LoginPromptVisibility))]
    [NotifyPropertyChangedFor(nameof(PlayerPanelVisibility))]
    private bool isAuthenticated;

    [ObservableProperty]
    private bool isConnected = true;

    [ObservableProperty]
    private string title = "Not connected";

    [ObservableProperty]
    private string artist = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayPauseGlyph))]
    private bool isPlaying;

    [ObservableProperty]
    private string? coverImagePath;

    [ObservableProperty]
    private bool canSkipPrevious = true;

    [ObservableProperty]
    private bool canSkipNext = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InverseProgressFraction))]
    private double progressFraction;

    [ObservableProperty]
    private double backgroundOpacity = 0.85;

    [ObservableProperty]
    private double windowLeft;

    [ObservableProperty]
    private double windowTop;

    [ObservableProperty]
    private bool startWithWindows;

    [ObservableProperty]
    private bool isArmedToOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusMessageVisibility))]
    private string? statusMessage;

    public Visibility StatusMessageVisibility => string.IsNullOrEmpty(StatusMessage) ? Visibility.Collapsed : Visibility.Visible;

    [ObservableProperty]
    private NocturneTheme currentTheme = NocturneTheme.Grey;

    [ObservableProperty]
    private string elapsedTimeLabel = "0:00";

    [ObservableProperty]
    private string durationLabel = "0:00";

    [ObservableProperty]
    private int volume = 50;

    [ObservableProperty]
    private bool isVolumePopupOpen;

    public Visibility LoginPromptVisibility => IsAuthenticated ? Visibility.Collapsed : Visibility.Visible;

    public Visibility PlayerPanelVisibility => IsAuthenticated ? Visibility.Visible : Visibility.Collapsed;

    public string PlayPauseGlyph => IsPlaying ? "⏸" : "▶";

    /// <summary>Complements <see cref="ProgressFraction"/> so a two-column Grid can render a proportional bar.</summary>
    public double InverseProgressFraction => 1 - ProgressFraction;

    public OverlayViewModel(
        ISpotifyAuthService authService,
        ISpotifyPlayerService playerService,
        INowPlayingWatcher watcher,
        IImageCache imageCache,
        IAppConfigStore configStore,
        StartupRegistrationService startupRegistrationService,
        ILogger<OverlayViewModel> logger)
    {
        _authService = authService;
        _playerService = playerService;
        _watcher = watcher;
        _imageCache = imageCache;
        _configStore = configStore;
        _startupRegistrationService = startupRegistrationService;
        _logger = logger;
        _dispatcher = Dispatcher.CurrentDispatcher;

        // Ticks locally between polls so the progress bar moves smoothly instead of jumping every
        // 2-3s; each new poll re-syncs it to the authoritative server value, correcting any drift.
        _progressTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _progressTimer.Tick += (_, _) => TickProgress();

        // A click "arms" the card (shows a highlight); a second click within this window opens
        // Spotify. This avoids opening Spotify by accident while just dragging or glancing at it.
        _armResetTimer = new DispatcherTimer { Interval = ArmWindow };
        _armResetTimer.Tick += (_, _) =>
        {
            _armResetTimer.Stop();
            IsArmedToOpen = false;
        };

        // Debounces volume pushes while the user drags the slider, instead of hammering the API
        // on every intermediate value.
        _volumePushTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _volumePushTimer.Tick += (_, _) =>
        {
            _volumePushTimer.Stop();
            _ = PushVolumeAsync();
        };

        _watcher.NowPlayingChanged += OnNowPlayingChanged;
    }

    [RelayCommand]
    private void ToggleVolumePopup()
    {
        IsVolumePopupOpen = !IsVolumePopupOpen;
    }

    partial void OnVolumeChanged(int value)
    {
        if (_isSyncingVolume)
        {
            return;
        }

        _volumePushTimer.Stop();
        _volumePushTimer.Start();
    }

    private async Task PushVolumeAsync()
    {
        try
        {
            await _playerService.SetVolumeAsync(Volume);
        }
        catch (NoActiveDeviceException)
        {
            StatusMessage = "No active Spotify device. Open Spotify somewhere first.";
        }
        catch (PlaybackRestrictedException)
        {
            // Some devices (e.g. certain speakers) don't support remote volume control — ignore quietly.
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to set volume");
        }
    }

    /// <summary>Called when the card (not a button) is clicked. First click arms; second click opens Spotify.</summary>
    public void OnCardClicked()
    {
        if (!IsAuthenticated)
        {
            return;
        }

        if (IsArmedToOpen)
        {
            _armResetTimer.Stop();
            IsArmedToOpen = false;
            OpenInSpotify();
        }
        else
        {
            _logger.LogInformation("Card armed, waiting for confirm click");
            IsArmedToOpen = true;
            _armResetTimer.Stop();
            _armResetTimer.Start();
        }
    }

    private void OpenInSpotify()
    {
        string target = _lastTrackUri ?? "spotify:";
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            _logger.LogInformation("Opened Spotify via {Target}", target);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to open Spotify for {Target}", target);
            StatusMessage = "Could not open Spotify.";
        }
    }

    private void TickProgress()
    {
        if (_lastKnownDurationMs <= 0)
        {
            return;
        }

        double elapsedMs = (DateTime.UtcNow - _lastSyncUtc).TotalMilliseconds;
        double currentMs = Math.Min(_lastKnownProgressMs + elapsedMs, _lastKnownDurationMs);
        ProgressFraction = currentMs / _lastKnownDurationMs;
        ElapsedTimeLabel = FormatTime((int)currentMs);
    }

    private static string FormatTime(int milliseconds) =>
        TimeSpan.FromMilliseconds(Math.Max(0, milliseconds)).ToString(@"m\:ss");

    [RelayCommand]
    private void ToggleTheme()
    {
        CurrentTheme = CurrentTheme.Name == NocturneTheme.Blood.Name ? NocturneTheme.Grey : NocturneTheme.Blood;
        _ = SaveSettingsAsync();
    }

    /// <summary>Applies persisted user preferences. Call before the window is shown, to avoid a visible jump.</summary>
    public void ApplyLoadedSettings(AppSettings settings)
    {
        _isApplyingLoadedSettings = true;
        try
        {
            BackgroundOpacity = settings.Opacity;
            StartWithWindows = settings.StartWithWindows;
            CurrentTheme = NocturneTheme.FromName(settings.Theme);

            double defaultLeft = SystemParameters.WorkArea.Right - WindowWidth - ScreenEdgeMargin;
            double defaultTop = SystemParameters.WorkArea.Top + ScreenEdgeMargin;

            bool hasValidSavedPosition =
                settings.WindowLeft is double left && settings.WindowTop is double top &&
                left >= -WindowWidth && left <= SystemParameters.VirtualScreenWidth &&
                top >= -WindowHeight && top <= SystemParameters.VirtualScreenHeight;

            WindowLeft = hasValidSavedPosition ? settings.WindowLeft!.Value : defaultLeft;
            WindowTop = hasValidSavedPosition ? settings.WindowTop!.Value : defaultTop;
        }
        finally
        {
            _isApplyingLoadedSettings = false;
        }
    }

    /// <summary>Called by the window after a drag gesture completes, to persist the new position.</summary>
    public void OnWindowMoved(double left, double top)
    {
        WindowLeft = left;
        WindowTop = top;
        _ = SaveSettingsAsync();
    }

    public async Task SaveSettingsAsync()
    {
        var settings = new AppSettings
        {
            Opacity = BackgroundOpacity,
            StartWithWindows = StartWithWindows,
            WindowLeft = WindowLeft,
            WindowTop = WindowTop,
            Theme = CurrentTheme.Name
        };

        try
        {
            await _configStore.SaveAsync(settings);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to save settings");
        }
    }

    partial void OnBackgroundOpacityChanged(double value)
    {
        if (!_isApplyingLoadedSettings)
        {
            _ = SaveSettingsAsync();
        }
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (!_isApplyingLoadedSettings)
        {
            _startupRegistrationService.SetEnabled(value);
            _ = SaveSettingsAsync();
        }
    }

    public async Task InitializeAsync()
    {
        IsAuthenticated = await _authService.IsAuthenticatedAsync();

        if (IsAuthenticated)
        {
            _watcher.Start();
        }
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        try
        {
            StatusMessage = "Waiting for login in the browser...";
            await _authService.LoginAsync();
            IsAuthenticated = true;
            StatusMessage = null;
            _watcher.Start();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Login failed");
            StatusMessage = "Login failed. Try again.";
        }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        _watcher.Stop();
        _progressTimer.Stop();
        _armResetTimer.Stop();
        IsArmedToOpen = false;
        _lastTrackUri = null;
        await _authService.LogoutAsync();
        IsAuthenticated = false;
        Title = "Not connected";
        Artist = string.Empty;
        CoverImagePath = null;
        ProgressFraction = 0;
        ElapsedTimeLabel = "0:00";
        DurationLabel = "0:00";
    }

    [RelayCommand]
    private async Task PlayPauseAsync()
    {
        await ExecuteCommandAsync(() => IsPlaying ? _playerService.PauseAsync() : _playerService.ResumeAsync());
    }

    [RelayCommand]
    private async Task NextAsync()
    {
        await ExecuteCommandAsync(() => _playerService.SkipNextAsync());
    }

    [RelayCommand]
    private async Task PreviousAsync()
    {
        await ExecuteCommandAsync(() => _playerService.SkipPreviousAsync());
    }

    private async Task ExecuteCommandAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (NoActiveDeviceException)
        {
            StatusMessage = "No active Spotify device. Open Spotify somewhere first.";
            return;
        }
        catch (PlaybackRestrictedException)
        {
            StatusMessage = "Spotify doesn't allow this action right now (e.g. no previous track in this context).";
            return;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Playback command failed");
            StatusMessage = "Command failed. Try again.";
            return;
        }

        // The Web API needs a moment to propagate the change; wait briefly before polling again.
        await Task.Delay(400);
        await _watcher.ForcePollAsync();
    }

    private async void OnNowPlayingChanged(object? sender, NowPlayingUpdate update)
    {
        try
        {
            string? localCoverPath = null;
            if (update.Track?.CoverUrl is not null)
            {
                try
                {
                    localCoverPath = await _imageCache.GetLocalPathAsync(update.Track.CoverUrl);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to cache cover image");
                }
            }

            await _dispatcher.InvokeAsync(() =>
            {
                IsConnected = update.IsConnected;

                if (update.Track is null)
                {
                    Title = update.IsConnected ? "Nothing playing" : "Disconnected";
                    Artist = string.Empty;
                    IsPlaying = false;
                    CoverImagePath = null;
                    CanSkipPrevious = true;
                    CanSkipNext = true;
                    ProgressFraction = 0;
                    ElapsedTimeLabel = "0:00";
                    DurationLabel = "0:00";
                    _lastTrackUri = null;
                    _progressTimer.Stop();
                    return;
                }

                Title = update.Track.Title;
                Artist = update.Track.Artist;
                IsPlaying = update.Track.IsPlaying;
                CoverImagePath = localCoverPath;
                CanSkipPrevious = update.Track.CanSkipPrevious;
                CanSkipNext = update.Track.CanSkipNext;
                _lastTrackUri = update.Track.TrackUri;
                StatusMessage = null;

                _lastKnownProgressMs = update.Track.ProgressMs;
                _lastKnownDurationMs = update.Track.DurationMs;
                _lastSyncUtc = DateTime.UtcNow;
                ProgressFraction = _lastKnownDurationMs > 0 ? (double)_lastKnownProgressMs / _lastKnownDurationMs : 0;
                ElapsedTimeLabel = FormatTime(_lastKnownProgressMs);
                DurationLabel = FormatTime(_lastKnownDurationMs);

                if (update.Track.IsPlaying)
                {
                    _progressTimer.Start();
                }
                else
                {
                    _progressTimer.Stop();
                }

                // Don't clobber a value the user is actively dragging with a stale poll result.
                if (update.Track.VolumePercent is int volumePercent && !_volumePushTimer.IsEnabled)
                {
                    _isSyncingVolume = true;
                    Volume = volumePercent;
                    _isSyncingVolume = false;
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to process now-playing update");
        }
    }

    public void Dispose()
    {
        _progressTimer.Stop();
        _armResetTimer.Stop();
        _volumePushTimer.Stop();
        _watcher.NowPlayingChanged -= OnNowPlayingChanged;
        _watcher.Stop();
    }
}
