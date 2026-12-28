using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using RedTime.App.Pages;
using RedTime.Platform;

namespace RedTime.App;

public partial class MainWindow : Window
{
    private readonly DataFolder _folder;

    public MainWindow(DataFolder folder)
    {
        _folder = folder;
        InitializeComponent();

        var version = Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
        Nav.ItemsSource = new Page[]
        {
            new HomePage(),
            new UpcomingPage(Strings.NavLibrary, "\uE8F1", Strings.LibraryTitle, Strings.LibraryText),
            new UpcomingPage(Strings.NavJournal, "\uE787", Strings.JournalTitle, Strings.JournalText),
            new UpcomingPage(Strings.NavInbox, "\uE7B8", Strings.InboxTitle, Strings.InboxText),
            new SettingsPage(folder.Path, version),
        };
        Nav.SelectedIndex = 0;
    }

    /// <summary>Ramène la fenêtre devant, même si elle est réduite.</summary>
    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TitleBar.Paint(new WindowInteropHelper(this).Handle);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);

        // Vérifié seulement quand l'utilisateur regarde la fenêtre, donc sans minuterie.
        var running = InstanceSignal.IsRunning(InstanceRole.Agent, _folder.InstanceId);
        AgentDot.Fill = (Brush)FindResource(running ? "Green" : "TextSoft");
        AgentState.Text = running ? Strings.AgentRunning : Strings.AgentStopped;
    }

    private void OpenDataFolder(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(_folder.Path) { UseShellExecute = true })?.Dispose();
}
