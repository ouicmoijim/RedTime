using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

public partial class HomeView : UserControl
{
    public HomeView() => InitializeComponent();

    /// <summary>La case du mode essentiel, au-dessus du graphique.</summary>
    internal UIElement EssentialBox => (UIElement)Panel.Corner!;

    private void OnOpenNow(object sender, RoutedEventArgs e) => ((NowRow)((FrameworkElement)sender).DataContext).Open();

    private void OnShowAllNow(object sender, RoutedEventArgs e) => ((HomePage)DataContext).ShowAllNow();

    private void OnShowAll(object sender, RoutedEventArgs e) => ((HomePage)DataContext).ShowAll();
}
