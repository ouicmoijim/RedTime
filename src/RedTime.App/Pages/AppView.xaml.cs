using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RedTime.App.Dialogs;

namespace RedTime.App.Pages;

public partial class AppView : UserControl
{
    public AppView() => InitializeComponent();

    private AppPage Model => (AppPage)DataContext;

    private void OnRename(object sender, RoutedEventArgs e) => Model.Rename();

    private void OnAddTime(object sender, RoutedEventArgs e) => Model.AddTime();

    private void OnNewGroup(object sender, RoutedEventArgs e) => Model.AddToNewGroup();

    private void OnMerge(object sender, RoutedEventArgs e) => Model.Merge();

    private void OnIgnore(object sender, RoutedEventArgs e) => Model.Ignore();

    private void OnErase(object sender, RoutedEventArgs e) => Model.Erase();

    private void OnResetImage(object sender, RoutedEventArgs e) => Model.ResetImage();

    private void OnChooseImage(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.ImageChoose,
            Filter = $"{Strings.ImageFilter}|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.tif;*.tiff;*.webp",
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true && !Model.SetImage(dialog.FileName))
        {
            ConfirmDialog.Tell(Strings.ImageTitle, Strings.ImageFailed);
        }
    }
}
