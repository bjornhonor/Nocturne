using System.Windows;
using System.Windows.Input;
using SpotifyWidget.App.ViewModels;

namespace SpotifyWidget.App.Views;

public partial class OverlayWindow : Window
{
    private const double DragThreshold = 3;

    private readonly OverlayViewModel _viewModel;
    private SettingsWindow? _settingsWindow;

    public OverlayWindow(OverlayViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = _viewModel;

        Loaded += OverlayWindow_Loaded;
    }

    private async void OverlayWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.InitializeAsync();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        double startLeft = Left;
        double startTop = Top;

        DragMove();

        double movedDistance = Math.Sqrt(Math.Pow(Left - startLeft, 2) + Math.Pow(Top - startTop, 2));
        if (movedDistance > DragThreshold)
        {
            _viewModel.OnWindowMoved(Left, Top);
        }
        else
        {
            _viewModel.OnCardClicked();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        ShowSettings();
    }

    private void ThemeToggle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Mark handled so the window's own MouseLeftButtonDown (drag-to-move) doesn't also fire.
        e.Handled = true;
        _viewModel.ToggleThemeCommand.Execute(null);
    }

    public void ToggleVisibility()
    {
        if (IsVisible)
        {
            Hide();
        }
        else
        {
            Show();
            Activate();
        }
    }

    public void ShowSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_viewModel) { Owner = this };
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }

        _settingsWindow.Show();
        _settingsWindow.Activate();
    }
}
