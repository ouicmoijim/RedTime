using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;

namespace RedTime.App.Pages;

public partial class IgnoredView : UserControl
{
    public IgnoredView() => InitializeComponent();

    private void OnBringBack(object? sender, RoutedEventArgs e) =>
        ((IgnoredPage)DataContext!).BringBack((IgnoredRow)((Control)sender!).DataContext!);
}
