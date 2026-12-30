using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

public partial class IgnoredView : UserControl
{
    public IgnoredView() => InitializeComponent();

    private void OnBringBack(object sender, RoutedEventArgs e) =>
        ((IgnoredPage)DataContext).BringBack((IgnoredRow)((FrameworkElement)sender).DataContext);
}
