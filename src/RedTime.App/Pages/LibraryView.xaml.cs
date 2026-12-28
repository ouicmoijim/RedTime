using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

public partial class LibraryView : UserControl
{
    // Marges de la liste et place de la barre de défilement.
    private const double SideSpace = 80;

    public LibraryView() => InitializeComponent();

    private LibraryPage Model => (LibraryPage)DataContext;

    private void OnResize(object sender, SizeChangedEventArgs e) => Model.Fit(e.NewSize.Width - SideSpace);

    private void OnOpen(object sender, RoutedEventArgs e) => Model.Open((LibraryCard)((FrameworkElement)sender).DataContext);
}
