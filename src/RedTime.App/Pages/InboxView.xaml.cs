using System.Windows;
using System.Windows.Controls;
using RedTime.Core.Apps;

namespace RedTime.App.Pages;

public partial class InboxView : UserControl
{
    public InboxView() => InitializeComponent();

    private InboxViewModel Model => (InboxViewModel)DataContext;

    private static T Item<T>(object sender) => (T)((FrameworkElement)sender).DataContext;

    private void OnGame(object sender, RoutedEventArgs e) => Model.Classify(Item<PendingRow>(sender), AppKind.Game);

    private void OnSoftware(object sender, RoutedEventArgs e) => Model.Classify(Item<PendingRow>(sender), AppKind.Software);

    private void OnEmulator(object sender, RoutedEventArgs e)
    {
        var row = Item<PendingRow>(sender);
        ((MainWindow)Window.GetWindow(this)).AddEmulator(row.Id, row.CleanName);
    }

    private void OnIgnore(object sender, RoutedEventArgs e) => Model.Ignore(Item<PendingRow>(sender));

    private void OnProposeAgain(object sender, RoutedEventArgs e) => Model.ProposeAgain(Item<TrackedApp>(sender));
}
