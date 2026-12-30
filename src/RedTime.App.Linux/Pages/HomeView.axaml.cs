using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;

namespace RedTime.App.Pages;

public partial class HomeView : UserControl
{
    public HomeView() => InitializeComponent();

    private void OnOpenNow(object? sender, RoutedEventArgs e) => ((NowRow)((Control)sender!).DataContext!).Open();

    private void OnShowAllNow(object? sender, RoutedEventArgs e) => ((HomePage)DataContext!).ShowAllNow();

    private void OnShowAll(object? sender, RoutedEventArgs e) => ((HomePage)DataContext!).ShowAll();
}
