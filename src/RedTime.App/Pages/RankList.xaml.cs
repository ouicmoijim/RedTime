using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

/// <summary>Classement d'apps ou de groupes. Un clic ouvre la fiche.</summary>
public partial class RankList : ItemsControl
{
    public RankList() => InitializeComponent();

    private void OnOpen(object sender, RoutedEventArgs e) => ((RankRow)((FrameworkElement)sender).DataContext).Open();
}
