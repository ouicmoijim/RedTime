using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

public partial class LibraryView : UserControl
{
    // Marges de la liste et place de la barre de défilement.
    private const double SideSpace = 80;

    // De quoi voir deux rangées de cartes.
    private const double MinListHeight = 230;

    public LibraryView() => InitializeComponent();

    private LibraryPage Model => (LibraryPage)DataContext;

    private void OnResize(object sender, SizeChangedEventArgs e) => Model.Fit(e.NewSize.Width - SideSpace);

    private void OnHeight(object sender, SizeChangedEventArgs e) => Body.Height = Math.Max(
        Scroller.ActualHeight, Header.ActualHeight + Header.Margin.Top + Header.Margin.Bottom + MinListHeight);

    private void OnAddTime(object sender, RoutedEventArgs e) => Model.AddTime();

    private void OnImportSteam(object sender, RoutedEventArgs e) => Model.ImportSteam();

    private void OnOpen(object sender, RoutedEventArgs e) => Model.Open((LibraryCard)((FrameworkElement)sender).DataContext);
}
