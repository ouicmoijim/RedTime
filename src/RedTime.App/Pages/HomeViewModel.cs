using System.Collections.ObjectModel;
using System.Windows.Threading;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>
/// Accueil provisoire : ce qui est suivi en ce moment et les sessions du jour. Il sert à vérifier le
/// moteur; les statistiques arrivent à l'étape 3.
/// </summary>
public sealed class HomeViewModel : ObservableModel
{
    private readonly SessionReader _sessions;
    private readonly SettingsStore _settings;
    private readonly DispatcherTimer _timer;
    private CountingRules _rules;
    private bool _isVisible = true;

    public HomeViewModel(SessionReader sessions, SettingsStore settings)
    {
        _sessions = sessions;
        _settings = settings;
        _rules = settings.GetCountingRules();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        Refresh();
    }

    /// <summary>Apps ouvertes, dont le compteur avance.</summary>
    public ObservableCollection<SessionRow> Current { get; } = [];

    /// <summary>Toutes les sessions du jour, de la plus récente à la plus ancienne.</summary>
    public ObservableCollection<SessionRow> Today { get; } = [];

    public string TodayTotal { get; private set; } = string.Empty;

    public string CountingNote => _rules.Software == CountingMode.Active ? Strings.CountingNoteActive : Strings.CountingNoteOpen;

    public bool HasCurrent => Current.Count > 0;

    public bool HasToday => Today.Count > 0;

    public bool IsEmpty => !HasToday;

    /// <summary>Faux quand la fenêtre est réduite : le compteur s'arrête, puisque personne ne le voit.</summary>
    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible != value)
            {
                _isVisible = value;
                Refresh();
            }
        }
    }

    /// <summary>L'utilisateur a changé la façon de compter.</summary>
    public void ReloadRules()
    {
        _rules = _settings.GetCountingRules();
        Refresh();
    }

    public void Refresh()
    {
        if (!_isVisible)
        {
            _timer.Stop();
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var day = Interval.ForDay(DateOnly.FromDateTime(DateTime.Now), TimeZoneInfo.Local);
        var groups = SessionGroup.From(_sessions.Load(day, now, _rules));

        Update(Today, groups, day);
        Update(Current, [.. groups.Where(g => g.IsOpen)], day);
        TodayTotal = DurationText.Compact(
            groups.Aggregate(TimeSpan.Zero, (total, g) => total + g.CountedWithin(day)));
        NotifyAll();

        // Le compteur ne tourne que s'il a quelque chose à compter.
        _timer.IsEnabled = HasCurrent;
    }

    // Les lignes déjà affichées sont mises à jour sur place, sans être recréées chaque seconde.
    private static void Update(ObservableCollection<SessionRow> rows, IReadOnlyList<SessionGroup> groups, Interval day)
    {
        if (!rows.Select(r => r.Key).SequenceEqual(groups.Select(SessionRow.KeyOf)))
        {
            rows.Clear();
            foreach (var group in groups)
            {
                rows.Add(new SessionRow(group));
            }
        }

        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Update(groups[i], day);
        }
    }
}
