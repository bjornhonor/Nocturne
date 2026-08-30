using SpotifyWidget.Infrastructure.Security;

namespace SpotifyWidget.Tests.Security;

public sealed class DpapiTokenStoreTests : IDisposable
{
    private readonly string _tempDirectory;
    private readonly DpapiTokenStore _sut;

    public DpapiTokenStoreTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "SpotifyWidgetTests_" + Guid.NewGuid());
        _sut = new DpapiTokenStore(_tempDirectory);
    }

    [Fact]
    public async Task LoadRefreshTokenAsync_ReturnsNull_WhenNothingWasSaved()
    {
        string? result = await _sut.LoadRefreshTokenAsync();

        Assert.Null(result);
    }

    [Fact]
    public async Task SaveThenLoad_RoundTripsTheSameValue()
    {
        const string refreshToken = "test-refresh-token-12345";

        await _sut.SaveRefreshTokenAsync(refreshToken);
        string? loaded = await _sut.LoadRefreshTokenAsync();

        Assert.Equal(refreshToken, loaded);
    }

    [Fact]
    public async Task ClearAsync_RemovesTheStoredToken()
    {
        await _sut.SaveRefreshTokenAsync("some-token");

        await _sut.ClearAsync();
        string? loaded = await _sut.LoadRefreshTokenAsync();

        Assert.Null(loaded);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }
}
