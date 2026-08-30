using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using SpotifyWidget.App.Services;
using SpotifyWidget.App.ViewModels;
using SpotifyWidget.App.Views;
using SpotifyWidget.Core.Abstractions;
using SpotifyWidget.Core.Models;
using SpotifyWidget.Core.Options;
using SpotifyWidget.Infrastructure.Caching;
using SpotifyWidget.Infrastructure.Persistence;
using SpotifyWidget.Infrastructure.Security;
using SpotifyWidget.Infrastructure.Spotify;

namespace SpotifyWidget.App;

public partial class App : System.Windows.Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string appDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SpotifyWidget");

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(appDataDirectory, "logs", "log-.txt"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();

        _host = Host.CreateDefaultBuilder(e.Args)
            .UseSerilog()
            .ConfigureAppConfiguration(builder =>
            {
                builder.SetBasePath(AppContext.BaseDirectory);
                builder.AddJsonFile("appsettings.json", optional: false, reloadOnChange: false);
            })
            .ConfigureServices((context, services) =>
            {
                SpotifyOptions spotifyOptions = context.Configuration
                    .GetSection(SpotifyOptions.SectionName)
                    .Get<SpotifyOptions>()
                    ?? throw new InvalidOperationException("Missing 'Spotify' configuration section.");

                services.AddSingleton(spotifyOptions);
                services.AddHttpClient();

                services.AddSingleton<ITokenStore, DpapiTokenStore>();
                services.AddSingleton<IAppConfigStore, JsonAppConfigStore>();
                services.AddSingleton<IImageCache>(sp =>
                    new DiskImageCache(sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(DiskImageCache))));

                services.AddSingleton<ISpotifyAuthService, SpotifyAuthService>();
                services.AddSingleton<ISpotifyPlayerService, SpotifyPlayerService>();
                services.AddSingleton<INowPlayingWatcher, PollingNowPlayingWatcher>();

                services.AddSingleton<StartupRegistrationService>();
                services.AddSingleton<TrayIconService>();

                services.AddSingleton<OverlayViewModel>();
                services.AddSingleton<OverlayWindow>();
            })
            .Build();

        await _host.StartAsync();

        // Closing the overlay window (via its ✕, which just Hides it) must not quit the app —
        // only the tray icon's "Sair" does that, via ExitApplicationAsync below.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        IAppConfigStore configStore = _host.Services.GetRequiredService<IAppConfigStore>();
        AppSettings settings = await configStore.LoadAsync();

        OverlayViewModel viewModel = _host.Services.GetRequiredService<OverlayViewModel>();
        viewModel.ApplyLoadedSettings(settings);

        OverlayWindow overlayWindow = _host.Services.GetRequiredService<OverlayWindow>();
        overlayWindow.Show();

        TrayIconService trayIcon = _host.Services.GetRequiredService<TrayIconService>();
        trayIcon.ToggleWindowRequested += overlayWindow.ToggleVisibility;
        trayIcon.SettingsRequested += overlayWindow.ShowSettings;
        trayIcon.ExitRequested += () => _ = ExitApplicationAsync(viewModel);
    }

    private async Task ExitApplicationAsync(OverlayViewModel viewModel)
    {
        await viewModel.SaveSettingsAsync();
        Shutdown();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }

        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
