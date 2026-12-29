using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void OnAddEmulator(object sender, RoutedEventArgs e) =>
        ((MainWindow)Window.GetWindow(this)).AddEmulator(null, string.Empty);

    private void OnImportSteam(object sender, RoutedEventArgs e) => ((SettingsPage)DataContext).ImportSteam();

    private void OnExport(object sender, RoutedEventArgs e) => ((SettingsPage)DataContext).Export();

    private void OnRestore(object sender, RoutedEventArgs e) => ((SettingsPage)DataContext).Restore();

    private async void OnUpdate(object sender, RoutedEventArgs e) => await ((SettingsPage)DataContext).Updates.RunAsync();

    private void OnOpenDataFolder(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(((SettingsPage)DataContext).DataFolder) { UseShellExecute = true })?.Dispose();
}
