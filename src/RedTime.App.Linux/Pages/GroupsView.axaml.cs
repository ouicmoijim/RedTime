using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;

namespace RedTime.App.Pages;

public partial class GroupsView : UserControl
{
    public GroupsView() => InitializeComponent();

    private GroupsPage Model => (GroupsPage)DataContext!;

    private void OnNew(object? sender, RoutedEventArgs e) => Model.New();

    private void OnOpen(object? sender, RoutedEventArgs e) => ((GroupCard)((Control)sender!).DataContext!).Open();

    private void OnAccept(object? sender, RoutedEventArgs e) =>
        Model.Accept((GroupSuggestion)((Control)sender!).DataContext!);
}
