using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void OnAddEmulator(object sender, RoutedEventArgs e) =>
        ((MainWindow)Window.GetWindow(this)).AddEmulator(null, string.Empty);

    private void OnOpenDataFolder(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(((SettingsViewModel)DataContext).DataFolder) { UseShellExecute = true })?.Dispose();
}
