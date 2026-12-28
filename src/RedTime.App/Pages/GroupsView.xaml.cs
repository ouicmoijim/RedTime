using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

public partial class GroupsView : UserControl
{
    public GroupsView() => InitializeComponent();

    private GroupsPage Model => (GroupsPage)DataContext;

    private void OnNew(object sender, RoutedEventArgs e) => Model.New();

    private void OnOpen(object sender, RoutedEventArgs e) => ((GroupCard)((FrameworkElement)sender).DataContext).Open();

    private void OnAccept(object sender, RoutedEventArgs e) =>
        Model.Accept((GroupSuggestion)((FrameworkElement)sender).DataContext);
}
