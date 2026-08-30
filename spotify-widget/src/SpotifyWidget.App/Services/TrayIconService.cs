using System.Windows.Forms;

namespace SpotifyWidget.App.Services;

/// <summary>
/// System tray icon acting as the widget's control hub, since the borderless overlay window has
/// no title bar/close button of its own (the card's ✕ just hides it).
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    public event Action? ToggleWindowRequested;
    public event Action? SettingsRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Mostrar/Ocultar", null, (_, _) => ToggleWindowRequested?.Invoke());
        menu.Items.Add("Configurações...", null, (_, _) => SettingsRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitRequested?.Invoke());

        _notifyIcon = new NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = "Spotify Widget",
            Visible = true,
            ContextMenuStrip = menu
        };

        _notifyIcon.DoubleClick += (_, _) => ToggleWindowRequested?.Invoke();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }

    private static System.Drawing.Icon LoadAppIcon()
    {
        string? exePath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exePath))
        {
            try
            {
                return System.Drawing.Icon.ExtractAssociatedIcon(exePath) ?? System.Drawing.SystemIcons.Application;
            }
            catch
            {
                // Fall through to the system default below.
            }
        }

        return System.Drawing.SystemIcons.Application;
    }
}
