using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;

namespace RedTime.App.Pages;

public partial class GroupView : UserControl
{
    public GroupView() => InitializeComponent();

    private GroupPage Model => (GroupPage)DataContext!;

    private void OnRename(object? sender, RoutedEventArgs e) => Model.Rename();

    private void OnDelete(object? sender, RoutedEventArgs e) => Model.Delete();
}
