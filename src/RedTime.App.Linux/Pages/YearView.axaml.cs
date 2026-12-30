using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;

namespace RedTime.App.Pages;

public partial class YearView : UserControl
{
    public YearView() => InitializeComponent();

    private YearPage Model => (YearPage)DataContext!;

    private void OnPrevious(object? sender, RoutedEventArgs e) => Model.Move(-1);

    private void OnNext(object? sender, RoutedEventArgs e) => Model.Move(1);

    private void OnSave(object? sender, RoutedEventArgs e) => Model.SaveImage();
}
