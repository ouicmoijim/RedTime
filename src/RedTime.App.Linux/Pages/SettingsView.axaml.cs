using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;

namespace RedTime.App.Pages;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void OnImportSteam(object? sender, RoutedEventArgs e) => ((SettingsPage)DataContext!).ImportSteam();

    private void OnExport(object? sender, RoutedEventArgs e) => ((SettingsPage)DataContext!).Export();

    private void OnRestore(object? sender, RoutedEventArgs e) => ((SettingsPage)DataContext!).Restore();

    private void OnOpenDataFolder(object? sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(((SettingsPage)DataContext!).DataFolder) { UseShellExecute = true })?.Dispose();
}
