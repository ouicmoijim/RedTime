using System.Windows;
using System.Windows.Controls;
using RedTime.Core.Apps;

namespace RedTime.App.Pages;

public partial class InboxView : UserControl
{
    public InboxView() => InitializeComponent();

    private InboxPage Model => (InboxPage)DataContext;

    private static T Item<T>(object sender) => (T)((FrameworkElement)sender).DataContext;

    // La carte regardée est celle que visent K et L.
    private void OnLook(object sender, RoutedEventArgs e) => Model.Current = Item<PendingRow>(sender);

    private void OnGame(object sender, RoutedEventArgs e) => Model.Classify(Item<PendingRow>(sender), AppKind.Game);

    private void OnSoftware(object sender, RoutedEventArgs e) => Model.Classify(Item<PendingRow>(sender), AppKind.Software);

    private void OnEmulator(object sender, RoutedEventArgs e)
    {
        var row = Item<PendingRow>(sender);
        ((MainWindow)Window.GetWindow(this)).AddEmulator(row.Id, row.CleanName);
    }

    private void OnIgnore(object sender, RoutedEventArgs e) => Model.Ignore(Item<PendingRow>(sender));

    private void OnBringBack(object sender, RoutedEventArgs e) => Model.BringBack(Item<RemovedRow>(sender));
}
