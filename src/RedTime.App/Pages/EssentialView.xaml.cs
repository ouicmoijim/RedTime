using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

/// <summary>
/// Mode essentiel de l'accueil : l'app active, le temps d'écran du jour et le graphique. Tout tient dans la fenêtre,
/// sans défilement, et les chiffres grandissent avec elle : on la laisse ouverte, parfois loin des yeux.
/// </summary>
public partial class EssentialView : UserControl
{
    public EssentialView() => InitializeComponent();

    // Avant la mesure, et non après : le premier affichage a déjà ses vraies tailles.
    protected override Size MeasureOverride(Size constraint)
    {
        var digits = Math.Round(Math.Clamp(Math.Min(constraint.Width / 12.5, constraint.Height / 7.5), 40, 128));
        Stopwatch.FontSize = DayTotal.FontSize = digits;
        Stopwatch.LineHeight = DayTotal.LineHeight = Math.Round(digits * 1.12);

        // Le blanc qu'un chiffre porte à sa gauche : sans cela, le compteur paraît décalé de l'icône au-dessus.
        Stopwatch.Margin = new Thickness(-Math.Round(digits * 0.05), 0, 0, 0);
        Picture.Width = Picture.Height = Math.Round(Math.Clamp(digits * 0.7, 44, 84));
        AppName.FontSize = Math.Round(Math.Clamp(digits * 0.29, 18, 34));
        return base.MeasureOverride(constraint);
    }

    private void OnOpenLast(object sender, RoutedEventArgs e) => ((HomePage)DataContext).Last?.Open();
}
