using System.Windows;
using SpotifyWidget.App.ViewModels;

namespace SpotifyWidget.App.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow(OverlayViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
