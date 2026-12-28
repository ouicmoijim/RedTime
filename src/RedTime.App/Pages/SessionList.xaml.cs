using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

/// <summary>Sessions à relire et à corriger.</summary>
public partial class SessionList : ItemsControl
{
    public SessionList() => InitializeComponent();

    private static SessionRow Row(object sender) => (SessionRow)((FrameworkElement)sender).DataContext;

    private void OnOpen(object sender, RoutedEventArgs e) => Row(sender).Open();

    private void OnEdit(object sender, RoutedEventArgs e) => Row(sender).Edit();

    private void OnDelete(object sender, RoutedEventArgs e) => Row(sender).Delete();

    private void OnConfirm(object sender, RoutedEventArgs e) => Row(sender).Confirm();
}
