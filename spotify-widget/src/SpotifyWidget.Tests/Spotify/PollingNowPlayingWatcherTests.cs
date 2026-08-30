using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SpotifyWidget.Core.Abstractions;
using SpotifyWidget.Core.Exceptions;
using SpotifyWidget.Core.Models;
using SpotifyWidget.Core.Options;
using SpotifyWidget.Infrastructure.Spotify;

namespace SpotifyWidget.Tests.Spotify;

public sealed class PollingNowPlayingWatcherTests
{
    private static SpotifyOptions CreateOptions() => new()
    {
        ClientId = "test-client-id",
        RedirectUri = "http://127.0.0.1:5543/callback",
        PollingIntervalSeconds = 30 // long enough that the background loop won't tick during a test
    };

    [Fact]
    public async Task ForcePollAsync_RaisesUpdate_WithTrack_WhenSomethingIsPlaying()
    {
        var track = new NowPlayingInfo("Title", "Artist", "Album", null, true, 1000, 200000, "Device");
        var player = Substitute.For<ISpotifyPlayerService>();
        player.GetCurrentlyPlayingAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<NowPlayingInfo?>(track));

        var watcher = new PollingNowPlayingWatcher(player, CreateOptions(), NullLogger<PollingNowPlayingWatcher>.Instance);

        NowPlayingUpdate? received = null;
        watcher.NowPlayingChanged += (_, update) => received = update;

        await watcher.ForcePollAsync();

        Assert.NotNull(received);
        Assert.True(received!.IsConnected);
        Assert.Equal(track, received.Track);
    }

    [Fact]
    public async Task ForcePollAsync_RaisesIdleUpdate_WhenNothingIsPlaying()
    {
        var player = Substitute.For<ISpotifyPlayerService>();
        player.GetCurrentlyPlayingAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<NowPlayingInfo?>(null));

        var watcher = new PollingNowPlayingWatcher(player, CreateOptions(), NullLogger<PollingNowPlayingWatcher>.Instance);

        NowPlayingUpdate? received = null;
        watcher.NowPlayingChanged += (_, update) => received = update;

        await watcher.ForcePollAsync();

        Assert.NotNull(received);
        Assert.True(received!.IsConnected);
        Assert.Null(received.Track);
    }

    [Fact]
    public async Task ForcePollAsync_RaisesDisconnectedUpdate_WhenAuthFails()
    {
        var player = Substitute.For<ISpotifyPlayerService>();
        player.GetCurrentlyPlayingAsync(Arg.Any<CancellationToken>())
            .Returns<NowPlayingInfo?>(_ => throw new SpotifyAuthException("refresh failed"));

        var watcher = new PollingNowPlayingWatcher(player, CreateOptions(), NullLogger<PollingNowPlayingWatcher>.Instance);

        NowPlayingUpdate? received = null;
        watcher.NowPlayingChanged += (_, update) => received = update;

        await watcher.ForcePollAsync();

        Assert.NotNull(received);
        Assert.False(received!.IsConnected);
        Assert.Null(received.Track);
    }

    [Fact]
    public async Task Start_PollsRepeatedlyUntilStopped()
    {
        var player = Substitute.For<ISpotifyPlayerService>();
        player.GetCurrentlyPlayingAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<NowPlayingInfo?>(null));

        // The loop always polls once immediately on Start(), before waiting out the interval — no
        // need for a short interval here (and a near-zero one risks a tight loop that starves the pool).
        var watcher = new PollingNowPlayingWatcher(player, CreateOptions(), NullLogger<PollingNowPlayingWatcher>.Instance);

        var tcs = new TaskCompletionSource();
        watcher.NowPlayingChanged += (_, _) => tcs.TrySetResult();

        watcher.Start();
        try
        {
            await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            watcher.Stop();
        }

        _ = player.Received().GetCurrentlyPlayingAsync(Arg.Any<CancellationToken>());
    }
}
