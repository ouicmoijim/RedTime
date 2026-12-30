using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;
using RedTime.App.Controls;
using RedTime.App.Dialogs;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

public sealed class SettingsPage(AppServices services) : Page(services)
{
    private const string Auto = "auto";

    private const int NeverIdle = 0;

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

    public Choice<AnimationLevel>[] AnimationLevels { get; } =
    [
        new(Strings.AnimationsAll, AnimationLevel.All),
        new(Strings.AnimationsOpening, AnimationLevel.Opening),
        new(Strings.AnimationsNone, AnimationLevel.None),
    ];

    public AnimationLevel Animations
    {
        get => Motion.Level;
        set
        {
            Services.Settings.SetAnimations(value);
            Motion.Level = value;
        }
    }

    public StartupChoice Startup => Services.Startup;

    public Updates Updates => Services.Updates;

    public Choice<int>[] IdleDelays { get; } =
    [
        .. new[] { 1, 2, 5, 10, 15, 30, 60 }.Select(m => new Choice<int>(DurationText.Compact(TimeSpan.FromMinutes(m)), m)),
        new(Strings.IdleNever, NeverIdle),
    ];

    /// <summary>
    /// Un logiciel laissé au premier plan sans clavier, ni souris, ni vidéo cesse de compter après ce délai, en minutes,
    /// ou ne cesse jamais.
    /// </summary>
    public int IdleDelay
    {
        get => Services.Settings.GetIdleThreshold() is { } delay ? (int)delay.TotalMinutes : NeverIdle;
        set
        {
            if (value != IdleDelay)
            {
                Services.Settings.SetIdleThreshold(value == NeverIdle ? null : TimeSpan.FromMinutes(value));
                Services.NotifyConfigChanged();
            }
        }
    }

    public string LastBackup => Backups.List(Services.Folder.DatabasePath) is [var last, ..]
        ? Format.Text(Strings.BackupLast, $"{Format.ShortDay(Format.DayOf(last.Date))}, {Format.Time(last.Date)}")
        : Strings.BackupNone;

    public ObservableCollection<EmulatorRow> Emulators { get; } = [];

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
        Startup.Refresh();
        Emulators.Sync(
            Services.Apps.List(AppStatus.Tracked, AppKind.Emulator),
            r => r.Id,
            a => a.Id,
            a => new EmulatorRow(a, SetUsesFolderName),
            (row, a) => row.Update(a));
        NotifyAll();
    }

    protected override FrameworkElement CreateView() => new SettingsView { DataContext = this };

    private void SetUsesFolderName(TrackedApp app, bool value)
    {
        Services.Apps.SetUsesFolderName(app.Id, value);
        Services.NotifyConfigChanged();
    }
}

public sealed class EmulatorRow(TrackedApp app, Action<TrackedApp, bool> set) : ObservableModel
{
    private TrackedApp _app = app;

    public long Id => _app.Id;

    public string Name => _app.Name;

    public bool UsesFolderName
    {
        get => _app.UsesFolderName;
        set => set(_app, value);
    }

    public void Update(TrackedApp current)
    {
        _app = current;
        NotifyAll();
    }

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => Name;
}
