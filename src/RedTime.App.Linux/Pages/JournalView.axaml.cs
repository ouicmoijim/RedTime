using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;

namespace RedTime.App.Pages;

public partial class JournalView : UserControl
{
    public JournalView() => InitializeComponent();

    private JournalPage Model => (JournalPage)DataContext!;

    private void OnPrevious(object? sender, RoutedEventArgs e) => Model.Move(-1);

    private void OnNext(object? sender, RoutedEventArgs e) => Model.Move(1);

    private void OnToday(object? sender, RoutedEventArgs e) => Model.Day = Format.Today;

    private void OnAddTime(object? sender, RoutedEventArgs e) => Model.AddTime();

    private void OnShowLong(object? sender, RoutedEventArgs e) => Model.ShowLong();
}
