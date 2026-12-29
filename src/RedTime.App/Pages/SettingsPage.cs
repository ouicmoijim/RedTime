using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;
using RedTime.App.Dialogs;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

public sealed class SettingsPage(AppServices services) : Page(services)
{
    private const string Auto = "auto";

    private CountingRules _rules = CountingRules.Default;

    public override string Name => Strings.NavSettings;

    public override string Icon => "\uE713";

    public string DataFolder => Services.Folder.Path;

    public string Version { get; } = Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);

    public Choice<string>[] Languages { get; } =
    [
        new(Strings.LanguageAuto, Auto),
        new(Strings.LanguageFrench, "fr"),
        new(Strings.LanguageEnglish, "en"),
    ];

    /// <summary>La fenêtre se reconstruit dans la nouvelle langue.</summary>
    public string Language
    {
        get => Services.Settings.GetLanguage() ?? Auto;
        set
        {
            if (value != Language)
            {
                Services.Settings.SetLanguage(value == Auto ? null : value);
                Services.NotifyConfigChanged();
                ((MainWindow)Application.Current.MainWindow).OnLanguageChanged();
            }
        }
    }

    public Choice<DayOfWeek>[] WeekStarts { get; } =
        [.. new[] { DayOfWeek.Monday, DayOfWeek.Sunday, DayOfWeek.Saturday }.Select(d => new Choice<DayOfWeek>(Format.DayName(d), d))];

    /// <summary>Change le découpage des semaines, y compris pour le temps déjà enregistré.</summary>
    public DayOfWeek WeekStart
    {
        get => Format.WeekStart;
        set
        {
            if (value != WeekStart)
            {
                Services.Settings.SetWeekStart(value);
                Format.WeekStart = value;
                Services.NotifyChanged();
            }
        }
    }

    public StartupChoice Startup => Services.Startup;

    public Updates Updates => Services.Updates;

    public Choice<int>[] IdleDelays { get; } =
        [.. new[] { 1, 2, 5, 10, 15, 30, 60 }.Select(m => new Choice<int>(DurationText.Compact(TimeSpan.FromMinutes(m)), m))];

    /// <summary>Un logiciel laissé sans clavier ni souris cesse de compter après ce délai, en minutes.</summary>
    public int IdleDelay
    {
        get => (int)Services.Settings.GetIdleThreshold().TotalMinutes;
        set
        {
            if (value != IdleDelay)
            {
                Services.Settings.SetIdleThreshold(TimeSpan.FromMinutes(value));
                Services.NotifyConfigChanged();
            }
        }
    }

    public string LastBackup => Backups.List(Services.Folder.DatabasePath) is [var last, ..]
        ? Format.Text(Strings.BackupLast, $"{Format.ShortDay(Format.DayOf(last.Date))}, {Format.Time(last.Date)}")
        : Strings.BackupNone;

    public ObservableCollection<SoftwareRow> Software { get; } = [];

    public ObservableCollection<EmulatorRow> Emulators { get; } = [];

    public bool HasNoSoftware => Software.Count == 0;

    /// <summary>Réglage général : un logiciel laissé derrière une autre fenêtre ne compte pas.</summary>
    public bool OnlyWhenUsed
    {
        get => _rules.Software == CountingMode.Active;
        set
        {
            Services.Settings.SetCountingRules(new CountingRules(ToMode(value)));
            Services.NotifyConfigChanged();
        }
    }

    /// <summary>L'agent ferme tout, remet la copie en place, puis rouvre la fenêtre.</summary>
    public void Restore()
    {
        if (RestoreDialog.Ask(Backups.List(Services.Folder.DatabasePath)) is { } backup)
        {
            Services.Settings.SetRestoreFrom(backup.Name);
            Program.EnsureAgent(Services.Folder);
            InstanceSignal.Send(InstanceRole.Agent, Services.Folder.InstanceId, InstanceCommand.Restore, TimeSpan.FromSeconds(3));
        }
    }

    public void Export()
    {
        var dialog = new SaveFileDialog
        {
            FileName = $"RedTime {Format.Today:yyyy-MM-dd}",
            Filter = $"{Strings.ExportCsv} (*.csv)|*.csv|{Strings.ExportJson} (*.json)|*.json",
            AddExtension = true,
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) != true)
        {
            return;
        }

        try
        {
            ExportTo(dialog.FileName);
            Services.Corrections.Tell(Format.Text(Strings.ExportDone, Path.GetFileName(dialog.FileName)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Services.Corrections.Tell(Strings.ExportFailed);
        }
    }

    private void ExportTo(string path)
    {
        var exporter = new Exporter(Services.Connection, TimeZoneInfo.Local);
        using var file = File.Create(path);
        if (Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
        {
            exporter.WriteJson(file);
        }
        else
        {
            exporter.WriteCsv(file, Strings.ExportWords, Format.Culture);
        }
    }

    public void ImportSteam() => Services.Corrections.ImportSteam();

    public override void Refresh()
    {
        _rules = Services.Settings.GetCountingRules();
        Startup.Refresh();
        Update(Software, AppKind.Software, app => new SoftwareRow(app, SetMode));
        Update(Emulators, AppKind.Emulator, app => new EmulatorRow(app, SetUsesFolderName));
        NotifyAll();
    }

    internal static CountingMode ToMode(bool onlyWhenUsed) => onlyWhenUsed ? CountingMode.Active : CountingMode.Open;

    protected override FrameworkElement CreateView() => new SettingsView { DataContext = this };

    private void Update<T>(ObservableCollection<T> rows, AppKind kind, Func<TrackedApp, T> create)
        where T : AppRow
    {
        var apps = Services.Apps.List(AppStatus.Tracked, kind);
        rows.Sync(apps, r => r.Id, a => a.Id, create, (row, a) => row.Update(a, _rules));
    }

    private void SetMode(TrackedApp app, CountingMode mode)
    {
        // Même choix que le réglage général : l'app recommence à le suivre.
        Services.Apps.SetCounting(app.Id, mode == _rules.Software ? null : mode);
        Services.NotifyConfigChanged();
    }

    private void SetUsesFolderName(TrackedApp app, bool value)
    {
        Services.Apps.SetUsesFolderName(app.Id, value);
        Services.NotifyConfigChanged();
    }
}

public abstract class AppRow(TrackedApp app) : ObservableModel
{
    public long Id => App.Id;

    public string Name => App.Name;

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => Name;

    protected TrackedApp App { get; private set; } = app;

    protected CountingRules Rules { get; private set; } = CountingRules.Default;

    public void Update(TrackedApp app, CountingRules rules)
    {
        App = app;
        Rules = rules;
        NotifyAll();
    }
}

public sealed class SoftwareRow(TrackedApp app, Action<TrackedApp, CountingMode> set) : AppRow(app)
{
    public bool OnlyWhenUsed
    {
        get => Rules.ModeOf(App) == CountingMode.Active;
        set => set(App, SettingsPage.ToMode(value));
    }

    public string State => (OnlyWhenUsed ? Strings.CountingWhenUsed : Strings.CountingWhenOpen)
        + (App.Counting is null ? string.Empty : Strings.CountingException);
}

public sealed class EmulatorRow(TrackedApp app, Action<TrackedApp, bool> set) : AppRow(app)
{
    public bool UsesFolderName
    {
        get => App.UsesFolderName;
        set => set(App, value);
    }
}
