using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Threading;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>
/// Accueil provisoire : ce qui est suivi en ce moment et les sessions du jour. Il sert à vérifier le
/// moteur; les statistiques arrivent à l'étape 3.
/// </summary>
public sealed class HomeViewModel : INotifyPropertyChanged
{
    private readonly SessionReader _sessions;
    private readonly DispatcherTimer _timer;
    private bool _isVisible = true;

    public HomeViewModel(SessionReader sessions)
    {
        _sessions = sessions;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        Refresh();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Apps ouvertes, dont le compteur avance.</summary>
    public ObservableCollection<SessionRow> Current { get; } = [];

    /// <summary>Toutes les sessions du jour, de la plus récente à la plus ancienne.</summary>
    public ObservableCollection<SessionRow> Today { get; } = [];

    public string TodayTotal { get; private set; } = string.Empty;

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

    public void Refresh()
    {
        if (!_isVisible)
        {
            _timer.Stop();
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var day = Interval.ForDay(DateOnly.FromDateTime(DateTime.Now), TimeZoneInfo.Local);
        var groups = SessionGroup.From(_sessions.Load(day, now));

        Update(Today, groups, day);
        Update(Current, [.. groups.Where(g => g.IsOpen)], day);
        TodayTotal = DurationText.Compact(
            groups.Aggregate(TimeSpan.Zero, (total, g) => total + g.CountedWithin(day)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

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
