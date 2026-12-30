using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;

namespace RedTime.App.Pages;

/// <summary>Classement d'apps ou de groupes. Un clic ouvre la fiche.</summary>
public partial class RankList : ItemsControl
{
    public RankList() => InitializeComponent();

    protected override Type StyleKeyOverride => typeof(ItemsControl);

    /// <summary>Le bilan s'en passe : on y regarde une année, on n'y fait pas le tri. La touche L y marche aussi.</summary>
    public bool HasIgnore { get; init; } = true;

    private void OnOpen(object? sender, RoutedEventArgs e) => ((RankRow)((Control)sender!).DataContext!).Open();
}
