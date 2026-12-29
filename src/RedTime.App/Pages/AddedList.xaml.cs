using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

/// <summary>Temps ajouté à la main ou importé, à part du temps mesuré.</summary>
public partial class AddedList : ItemsControl
{
    public AddedList() => InitializeComponent();

    private static AddedRow Row(object sender) => (AddedRow)((FrameworkElement)sender).DataContext;

    private void OnEdit(object sender, RoutedEventArgs e) => Row(sender).Corrections.Edit(Row(sender).Entry);

    private void OnDelete(object sender, RoutedEventArgs e) => Row(sender).Corrections.Delete(Row(sender).Entry);
}
