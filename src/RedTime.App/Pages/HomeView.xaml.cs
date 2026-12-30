using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

public partial class HomeView : UserControl
{
    public HomeView() => InitializeComponent();

    private void OnOpenNow(object sender, RoutedEventArgs e) => ((NowRow)((FrameworkElement)sender).DataContext).Open();

    private void OnShowAllNow(object sender, RoutedEventArgs e) => ((HomePage)DataContext).ShowAllNow();

    private void OnShowAll(object sender, RoutedEventArgs e) => ((HomePage)DataContext).ShowAll();
}
