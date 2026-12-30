using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

/// <summary>Classement d'apps ou de groupes. Un clic ouvre la fiche.</summary>
public partial class RankList : ItemsControl
{
    public RankList() => InitializeComponent();

    /// <summary>Le bilan s'en passe : on y regarde une année, on n'y fait pas le tri. La touche L y marche aussi.</summary>
    public bool HasIgnore { get; init; } = true;

    private void OnOpen(object sender, RoutedEventArgs e) => ((RankRow)((FrameworkElement)sender).DataContext).Open();
}
