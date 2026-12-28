using System.Collections.ObjectModel;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

public sealed class SettingsViewModel(
    AppEditor editor, SettingsStore settings, string dataFolder, string version, Action onChanged) : ObservableModel
{
    private CountingRules _rules = CountingRules.Default;

    public string DataFolder => dataFolder;

    public string Version => version;

    public ObservableCollection<SoftwareRow> Software { get; } = [];

    public ObservableCollection<EmulatorRow> Emulators { get; } = [];

    public bool HasNoSoftware => Software.Count == 0;

    /// <summary>Réglage général : un logiciel laissé derrière une autre fenêtre ne compte pas.</summary>
    public bool OnlyWhenUsed
    {
        get => _rules.Software == CountingMode.Active;
        set
        {
            settings.SetCountingRules(new CountingRules(ToMode(value)));
            onChanged();
        }
    }

    public void Refresh()
    {
        _rules = settings.GetCountingRules();
        Update(Software, AppKind.Software, app => new SoftwareRow(app, SetMode));
        Update(Emulators, AppKind.Emulator, app => new EmulatorRow(app, SetUsesFolderName));
        NotifyAll();
    }

    internal static CountingMode ToMode(bool onlyWhenUsed) => onlyWhenUsed ? CountingMode.Active : CountingMode.Open;

    // Les lignes déjà affichées sont mises à jour sur place, pour garder le focus du clavier.
    private void Update<T>(ObservableCollection<T> rows, AppKind kind, Func<TrackedApp, T> create)
        where T : AppRow
    {
        var apps = editor.List(AppStatus.Tracked, kind);
        if (!rows.Select(r => r.Id).SequenceEqual(apps.Select(a => a.Id)))
        {
            rows.Clear();
            foreach (var app in apps)
            {
                rows.Add(create(app));
            }
        }

        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Update(apps[i], _rules);
        }
    }

    private void SetMode(TrackedApp app, CountingMode mode)
    {
        // Même choix que le réglage général : l'app recommence à le suivre.
        editor.SetCounting(app.Id, mode == _rules.Software ? null : mode);
        onChanged();
    }

    private void SetUsesFolderName(TrackedApp app, bool value)
    {
        editor.SetUsesFolderName(app.Id, value);
        onChanged();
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
        set => set(App, SettingsViewModel.ToMode(value));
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
