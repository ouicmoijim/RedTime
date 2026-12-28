using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using RedTime.Core.Apps;
using RedTime.Platform.Observation;
using RedTime.Platform.Storage;

namespace RedTime.App;

/// <summary>Une fenêtre ouverte, que l'utilisateur peut désigner comme son émulateur.</summary>
public sealed record WindowChoice(string Title, string ExeName, ProcessDetails Process, string? Description);

/// <summary>
/// Assistant « Ajouter un émulateur » : l'utilisateur montre la fenêtre, puis le nom du jeu dans son
/// titre, et RedTime en déduit la règle.
/// </summary>
public partial class EmulatorWindow : Window
{
    private readonly AppEditor _editor;
    private readonly long? _appId;
    private string? _pattern;

    /// <param name="appId">App déjà dans « À classer », ou <c>null</c> pour choisir parmi toutes les fenêtres.</param>
    public EmulatorWindow(AppEditor editor, long? appId, string name)
    {
        _editor = editor;
        _appId = appId;
        InitializeComponent();
        EmulatorName.Text = name;
        LoadWindows();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TitleBar.Paint(new WindowInteropHelper(this).Handle);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);

        // WPF ne montre la partie sélectionnée d'un texte qu'une fois qu'il a reçu le clavier.
        WindowTitle.Focus();
        if (Windows.SelectedItem is null)
        {
            Windows.Focus();
        }
    }

    private void LoadWindows()
    {
        var source = new WindowsProcessSource();
        var names = new Dictionary<uint, string>();
        source.List((id, _, exe) => names[id] = exe.ToString());

        var choices = new List<WindowChoice>();
        foreach (var window in OpenWindows.All())
        {
            if (window.ProcessId == Environment.ProcessId || !names.TryGetValue(window.ProcessId, out var exe))
            {
                continue;
            }

            using var handle = source.Open(window.ProcessId);
            var process = new ProcessDetails(exe, handle?.Path, handle?.PackageFamilyName);
            if (process.Path?.Contains(@":\Windows\", StringComparison.OrdinalIgnoreCase) == true
                || (_appId is not null && _editor.Find(process)?.Id != _appId))
            {
                continue;
            }

            choices.Add(new WindowChoice(window.Title, exe, process, handle?.Description));
        }

        Windows.ItemsSource = choices.DistinctBy(c => (c.Title, c.ExeName)).ToList();
        NoWindow.Visibility = choices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (choices.Count == 1)
        {
            Windows.SelectedIndex = 0;
        }

        Preview();
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => LoadWindows();

    private void OnWindowChosen(object sender, SelectionChangedEventArgs e)
    {
        if (Windows.SelectedItem is not WindowChoice choice)
        {
            WindowTitle.Text = string.Empty;
            return;
        }

        if (_appId is null)
        {
            EmulatorName.Text = _editor.Find(choice.Process)?.Name
                ?? (string.IsNullOrWhiteSpace(choice.Description)
                    ? Path.GetFileNameWithoutExtension(choice.ExeName)
                    : AppName.Clean(choice.Description));
        }

        WindowTitle.Text = choice.Title;
        var (start, length) = TitleRule.Guess(choice.Title, choice.ExeName);
        WindowTitle.Select(start, length);
        Preview();
    }

    private void OnTitleSelected(object sender, RoutedEventArgs e) => Preview();

    private void OnChanged(object sender, RoutedEventArgs e) => Preview();

    private void Preview()
    {
        // Appelé aussi pendant la construction de la fenêtre.
        if (Save is null || UseFolder is null)
        {
            return;
        }

        var hasSelection = WindowTitle.SelectionLength > 0;
        _pattern = hasSelection
            ? TitleRule.Build(WindowTitle.Text, WindowTitle.SelectionStart, WindowTitle.SelectionLength)
            : null;
        Detected.Text = (hasSelection, _pattern) switch
        {
            (true, not null) => Format.Text(Strings.EmulatorDetected, AppName.Clean(WindowTitle.SelectedText)),
            (true, null) => Strings.EmulatorBadSelection,
            _ => Strings.EmulatorNoSelection,
        };
        Save.IsEnabled = Windows.SelectedItem is not null
            && AppName.Clean(EmulatorName.Text).Length > 0
            && (_pattern is not null || UseFolder.IsChecked == true);
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var choice = (WindowChoice)Windows.SelectedItem;
        _editor.SaveEmulator(
            _appId ?? _editor.Find(choice.Process)?.Id,
            choice.Process,
            AppName.Clean(EmulatorName.Text),
            _pattern,
            UseFolder.IsChecked == true);
        DialogResult = true;
    }
}
