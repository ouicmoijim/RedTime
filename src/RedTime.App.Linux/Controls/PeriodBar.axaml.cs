using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;
using RedTime.App.Pages;

namespace RedTime.App.Controls;

/// <summary>Choix de la période : sa nature, puis laquelle.</summary>
public partial class PeriodBar : UserControl
{
    public PeriodBar() => InitializeComponent();

    private PeriodModel Model => (PeriodModel)DataContext!;

    private void OnPrevious(object? sender, RoutedEventArgs e) => Model.Move(-1);

    private void OnNext(object? sender, RoutedEventArgs e) => Model.Move(1);

    private void OnToday(object? sender, RoutedEventArgs e) => Model.GoToday();
}
