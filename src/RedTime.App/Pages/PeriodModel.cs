using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>La période affichée et la façon d'en changer.</summary>
/// <param name="firstDay">Premier jour avec du temps enregistré.</param>
public sealed class PeriodModel(Func<DateOnly?> firstDay) : ObservableModel
{
    private PeriodKind _kind = PeriodKind.Week;

    // Aucun jour choisi : la période suit aujourd'hui, même si minuit passe.
    private DateOnly? _anchor;
    private DateOnly _from = Format.Today.AddDays(-29);
    private DateOnly _to = Format.Today;

    public event Action? Changed;

    public static IReadOnlyList<Choice<PeriodKind>> Kinds =>
    [
        new(Strings.PeriodDay, PeriodKind.Day),
        new(Strings.PeriodWeek, PeriodKind.Week),
        new(Strings.PeriodMonth, PeriodKind.Month),
        new(Strings.PeriodYear, PeriodKind.Year),
        new(Strings.PeriodAll, PeriodKind.All),
        new(Strings.PeriodCustom, PeriodKind.Custom),
    ];

    public PeriodKind Kind
    {
        get => _kind;
        set
        {
            if (_kind == value)
            {
                return;
            }

            // Du mois d'octobre à « Semaine » : la dernière semaine d'octobre, pas celle d'aujourd'hui.
            var current = Current;
            if (_kind is not PeriodKind.All)
            {
                _anchor = current.Contains(Format.Today) ? null : current.Last;
            }

            if (value == PeriodKind.Custom && _kind is not PeriodKind.All)
            {
                (_from, _to) = (current.First, Min(current.Last, Format.Today));
            }

            _kind = value;
            Notify();
        }
    }

    public Period Current => _kind switch
    {
        PeriodKind.All => new Period(PeriodKind.All, Min(firstDay() ?? Format.Today, Format.Today), Format.Today),
        PeriodKind.Custom => new Period(PeriodKind.Custom, _from, _to),
        _ => Period.Containing(_kind, _anchor ?? Format.Today, Format.WeekStart),
    };

    public DateOnly From
    {
        get => _from;
        set => SetDates(value, _to < value ? value : _to);
    }

    public DateOnly To
    {
        get => _to;
        set => SetDates(_from > value ? value : _from, value);
    }

    public string Title => Format.Period(Current);

    public bool IsCustom => _kind == PeriodKind.Custom;

    public bool CanMove => _kind != PeriodKind.All;

    public bool CanGoNext => CanMove && Current.Last < Format.Today;

    public bool CanGoPrevious => CanMove && firstDay() < Current.First;

    public bool CanGoToday => CanMove && !Current.Contains(Format.Today);

    public void Move(int by)
    {
        var period = Current.Shift(by);
        if (_kind == PeriodKind.Custom)
        {
            SetDates(period.First, period.Last);
            return;
        }

        _anchor = period.Contains(Format.Today) ? null : period.First;
        Notify();
    }

    public void GoToday()
    {
        if (_kind == PeriodKind.Custom)
        {
            SetDates(Format.Today.AddDays(1 - Current.Days), Format.Today);
            return;
        }

        _anchor = null;
        Notify();
    }

    /// <summary>Ouvre la période d'une barre du graphique.</summary>
    public void Open(PeriodKind kind, DateOnly day)
    {
        _kind = kind;
        _anchor = Period.Containing(kind, day, Format.WeekStart).Contains(Format.Today) ? null : day;
        Notify();
    }

    /// <summary>La date d'aujourd'hui ou les données ont pu changer.</summary>
    public void Refresh() => NotifyAll();

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

    private void SetDates(DateOnly from, DateOnly to)
    {
        if ((from, to) != (_from, _to))
        {
            (_from, _to) = (from, to);
            Notify();
        }
    }

    private void Notify()
    {
        NotifyAll();
        Changed?.Invoke();
    }
}
