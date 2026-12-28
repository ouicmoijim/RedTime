using Microsoft.Data.Sqlite;
using RedTime.App.Pages;
using RedTime.Core.Statistics;
using RedTime.Platform;
using RedTime.Platform.Storage;

namespace RedTime.App;

/// <summary>Passer d'une page à l'autre.</summary>
public interface INavigator
{
    void OpenApp(long appId);

    void OpenGroup(long groupId);

    void GoBack();
}

/// <summary>Ce que les pages partagent : la base, les icônes et la période choisie.</summary>
public sealed class AppServices
{
    public AppServices(DataFolder folder, SqliteConnection connection)
    {
        Folder = folder;
        Apps = new AppEditor(connection);
        Groups = new GroupStore(connection);
        Sessions = new SessionReader(connection);
        SessionEditor = new SessionEditor(connection);
        Stats = new StatsReader(connection);
        Settings = new SettingsStore(connection);
        Icons = new IconStore(folder.Path, Apps);
        Period = new PeriodModel(() => Stats.FirstDay(TimeZoneInfo.Local));
        Corrections = new SessionCorrections(this);
    }

    public DataFolder Folder { get; }

    public AppEditor Apps { get; }

    public GroupStore Groups { get; }

    public SessionReader Sessions { get; }

    public SessionEditor SessionEditor { get; }

    public StatsReader Stats { get; }

    public SettingsStore Settings { get; }

    public IconStore Icons { get; }

    /// <summary>La même sur l'accueil, les groupes et les fiches : passer de l'un à l'autre ne la change pas.</summary>
    public PeriodModel Period { get; }

    public SessionCorrections Corrections { get; }

    /// <summary>Fourni par la fenêtre.</summary>
    public INavigator Navigator { get; set; } = null!;

    /// <summary>Les pages doivent se remettre à jour.</summary>
    public event Action? Changed;

    /// <summary>Un changement que l'agent n'a pas à connaître, comme un groupe ou une session corrigée.</summary>
    public void NotifyChanged() => Changed?.Invoke();

    /// <summary>L'utilisateur a changé un réglage ou classé une app. L'agent relit la base.</summary>
    public void NotifyConfigChanged()
    {
        InstanceSignal.Send(InstanceRole.Agent, Folder.InstanceId, InstanceCommand.ConfigChanged);
        NotifyChanged();
    }

    public StatsResult Compute(Period period, StatsFilter? filter = null)
    {
        var now = DateTimeOffset.UtcNow;
        var data = Stats.Load(period.ToLoad(TimeZoneInfo.Local), now, Settings.GetCountingRules());
        return StatsService.Compute(data, period, now, TimeZoneInfo.Local, filter);
    }

    /// <summary>« Depuis toujours », jusqu'à aujourd'hui.</summary>
    public Period AllTime() =>
        new(PeriodKind.All, Stats.FirstDay(TimeZoneInfo.Local) is { } first && first < Format.Today ? first : Format.Today, Format.Today);
}
