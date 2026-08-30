namespace SpotifyWidget.Core.Models;

/// <summary>
/// Emitted by the polling watcher on every cycle. <see cref="Track"/> is null both when nothing is
/// playing (Idle) and when disconnected — check <see cref="IsConnected"/> to tell those apart.
/// </summary>
public sealed record NowPlayingUpdate(NowPlayingInfo? Track, bool IsConnected);
