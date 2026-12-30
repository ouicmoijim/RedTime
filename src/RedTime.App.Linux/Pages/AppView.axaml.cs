using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;
using RedTime.App.Dialogs;

namespace RedTime.App.Pages;

public partial class AppView : UserControl
{
    public AppView() => InitializeComponent();

    private AppPage Model => (AppPage)DataContext!;

    private void OnRename(object? sender, RoutedEventArgs e) => Model.Rename();

    private void OnAddTime(object? sender, RoutedEventArgs e) => Model.AddTime();

    private void OnNewGroup(object? sender, RoutedEventArgs e) => Model.AddToNewGroup();

    private void OnMerge(object? sender, RoutedEventArgs e) => Model.Merge();

    private void OnIgnore(object? sender, RoutedEventArgs e) => Model.Ignore();

    private void OnErase(object? sender, RoutedEventArgs e) => Model.Erase();

    private void OnResetImage(object? sender, RoutedEventArgs e) => Model.ResetImage();

    private void OnChooseImage(object? sender, RoutedEventArgs e)
    {
        if (Shell.AskImage(Strings.ImageChoose, Strings.ImageFilter) is { } path && !Model.SetImage(path))
        {
            ConfirmDialog.Tell(Strings.ImageTitle, Strings.ImageFailed);
        }
    }
}
