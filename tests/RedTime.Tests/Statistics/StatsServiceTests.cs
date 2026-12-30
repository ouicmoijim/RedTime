using System.Globalization;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.Tests.Statistics;

public class StatsServiceTests
{
    private static readonly TimeZoneInfo s_montreal = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");

    private static readonly TrackedApp s_celeste = new(1, AppKind.Game, "Celeste", AppStatus.Tracked, null);
    private static readonly TrackedApp s_photo = new(2, AppKind.Software, "Photo", AppStatus.Tracked, null);
    private static readonly TrackedApp s_menu = new(3, AppKind.Emulator, "Émulateur", AppStatus.Tracked, null);

    private readonly List<SessionTime> _sessions = [];
    private readonly List<ActiveTime> _active = [];
    private readonly List<ManualTime> _manual = [];

    // Mercredi 30 décembre 2026, 15 h.
    private readonly DateTimeOffset _now = Utc("2026-12-30T15:00");

    [Fact]
    public void Le_total_d_une_semaine_correspond_au_calcul_fait_a_la_main()
    {
        Session(s_celeste, "2026-12-28T20:00", "2026-12-28T22:30");
        Session(s_celeste, "2026-12-30T10:00", "2026-12-30T10:45");
        Session(s_photo, "2026-12-29T09:00", "2026-12-29T17:00", ("2026-12-29T09:00", "2026-12-29T10:15"), ("2026-12-29T16:00", "2026-12-29T16:05"));
        Session(s_menu, "2026-12-30T11:00", "2026-12-30T11:10");
        Session(s_celeste, "2026-12-20T10:00", "2026-12-20T12:00");

        var week = Compute(PeriodKind.Week);

        // 2 h 30 + 45 min + 10 min de jeux, et 1 h 20 de logiciel utilisé.
        Assert.Equal((TimeSpan.FromMinutes(205), TimeSpan.FromMinutes(80)), (week.Games, week.Software));
        Assert.Equal(TimeSpan.FromMinutes(285), week.Total);
        Assert.Equal([150, 0, 55, 0, 0, 0, 0], week.Buckets.Select(b => b.Games.TotalMinutes));
        Assert.Equal([0, 80, 0, 0, 0, 0, 0], week.Buckets.Select(b => b.Software.TotalMinutes));

        // Trois jours écoulés : lundi, mardi, mercredi.
        Assert.Equal(TimeSpan.FromMinutes(95), week.AveragePerDay);
        Assert.Equal((4, 3), (week.Sessions, week.Streak));
        Assert.Equal((s_celeste, Utc("2026-12-28T20:00"), TimeSpan.FromMinutes(150)), (week.Longest!.App, week.Longest.Start, week.Longest.Time));
        Assert.Equal([("Celeste", 195.0, 2), ("Photo", 80, 1), ("Émulateur", 10, 1)], week.Apps.Select(a => (a.App.Name, a.Time.TotalMinutes, a.Sessions)));
        Assert.Null(week.Previous);
    }

    [Fact]
    public void Une_session_qui_passe_minuit_est_partagee_entre_les_barres()
    {
        Session(s_celeste, "2026-12-28T23:00", "2026-12-29T01:00");

        Assert.Equal([60, 60, 0, 0, 0, 0, 0], Compute(PeriodKind.Week).Buckets.Select(b => b.Total.TotalMinutes));
        Assert.Equal(60, Compute(PeriodKind.Day, "2026-12-28").Total.TotalMinutes);

        var day = Compute(PeriodKind.Day, "2026-12-29");
        Assert.Equal(60, day.Total.TotalMinutes);
        Assert.Equal(60, day.Buckets[0].Total.TotalMinutes);
        Assert.Equal(24, day.Buckets.Count);
    }

    [Theory]
    [InlineData("2027-03-14", 23, 3)]
    [InlineData("2027-11-07", 25, 1)]
    public void Un_jour_de_changement_d_heure_a_le_bon_nombre_de_barres(string date, int hours, int thirdHour)
    {
        Session(s_celeste, date + "T00:00", date + "T06:00");

        var day = Compute(PeriodKind.Day, date);

        Assert.Equal(hours, day.Buckets.Count);
        Assert.Equal(thirdHour, day.Buckets[2].Start.Hour);
        Assert.Equal(6 + hours - 24, day.Total.TotalHours);
        Assert.Equal(day.Total, TimeSpan.FromSeconds(day.Buckets.Sum(b => b.Total.TotalSeconds)));
    }

    [Theory]
    [InlineData("2027-03-08", 167)]
    [InlineData("2027-11-01", 169)]
    [InlineData("2026-12-28", 168)]
    public void Une_semaine_de_changement_d_heure_compte_toutes_ses_heures(string monday, int hours)
    {
        Session(s_celeste, "2026-01-01T00:00", "2028-01-01T00:00");

        Assert.Equal(hours, Compute(PeriodKind.Week, monday).Total.TotalHours);
    }

    [Fact]
    public void Une_periode_en_cours_se_compare_a_la_meme_portion_de_la_precedente()
    {
        Session(s_celeste, "2026-12-29T10:00", "2026-12-29T12:00");
        Session(s_celeste, "2026-12-22T10:00", "2026-12-22T11:00");

        // Mercredi précédent : une demi-heure avant 15 h, une demi-heure après.
        Session(s_celeste, "2026-12-23T14:30", "2026-12-23T15:30");
        Session(s_celeste, "2026-12-24T10:00", "2026-12-24T20:00");

        Assert.Equal(TimeSpan.FromMinutes(90), Compute(PeriodKind.Week).Previous);
        Assert.Equal(TimeSpan.FromHours(12), Compute(PeriodKind.Week, "2026-12-22").Total);
    }

    [Fact]
    public void Le_bilan_d_une_annee_donne_son_meilleur_mois_et_les_dates_de_sa_plus_longue_serie()
    {
        // La veille du 1er janvier compte pour l'année d'avant : la série commence le 1er.
        Session(s_celeste, "2025-12-31T20:00", "2025-12-31T21:00");
        Session(s_celeste, "2026-01-01T20:00", "2026-01-01T21:00");
        Session(s_photo, "2026-03-14T09:00", "2026-03-14T14:00", ("2026-03-14T09:00", "2026-03-14T13:30"));
        Session(s_celeste, "2026-07-03T20:00", "2026-07-03T23:00");
        Session(s_celeste, "2026-07-04T22:00", "2026-07-05T00:30");
        Session(s_celeste, "2026-08-10T20:00", "2026-08-10T21:00");
        Session(s_celeste, "2026-08-11T20:00", "2026-08-11T21:00");

        var year = Compute(PeriodKind.Year);

        Assert.Equal((new DateTime(2026, 7, 1), 5.5), (year.Busiest!.Start, year.Busiest.Total.TotalHours));
        Assert.Equal((3, Date("2026-07-03")), (year.Streak, year.StreakStart));
        Assert.Equal((s_photo, 4.5), (year.Longest!.App, year.Longest.Time.TotalHours));
        Assert.Equal(["Celeste", "Photo"], year.Apps.Select(a => a.App.Name));

        // Deux séries aussi longues : la première.
        Assert.Equal((2, Date("2026-07-04")), Streak("2026-07-04", "2026-08-31"));

        // Une année sans rien.
        var empty = Compute(PeriodKind.Year, "2024-05-01");
        Assert.Null(empty.Busiest);
        Assert.Equal((0, null), (empty.Streak, empty.StreakStart));

        (int, DateOnly?) Streak(string first, string last)
        {
            var result = Compute(new Period(PeriodKind.Custom, Date(first), Date(last)));
            return (result.Streak, result.StreakStart);
        }
    }

    [Fact]
    public void Une_app_a_deux_temps_au_premier_plan_et_ouverte()
    {
        Session(s_photo, "2026-12-29T09:00", "2026-12-29T17:00", ("2026-12-29T09:00", "2026-12-29T10:00"));

        Assert.Equal(1, Compute(PeriodKind.Week).Total.TotalHours);
        Assert.Equal(8, Compute(PeriodKind.Week, mode: CountingMode.Open).Total.TotalHours);
    }

    [Fact]
    public void Le_temps_d_ecran_ne_depasse_jamais_les_heures_ecoulees()
    {
        // Retoucher des photos puis jouer, avec l'autre app et un émulateur ouverts derrière.
        Session(s_photo, "2026-12-29T09:00", "2026-12-29T12:00", ("2026-12-29T09:00", "2026-12-29T10:30"), ("2026-12-29T11:30", "2026-12-29T12:00"));
        Session(s_celeste, "2026-12-29T10:00", "2026-12-29T12:00", ("2026-12-29T10:30", "2026-12-29T11:30"));
        _sessions.Add(new SessionTime(99, s_menu.Id, Utc("2026-12-29T09:00").ToUnixTimeSeconds(), Utc("2026-12-29T12:00").ToUnixTimeSeconds()));

        var screen = Compute(PeriodKind.Day, "2026-12-29");
        Assert.Equal(3, screen.Total.TotalHours);
        Assert.Equal([("Photo", 2.0), ("Celeste", 1)], screen.Apps.Select(a => (a.App.Name, a.Time.TotalHours)));
        Assert.Equal((30, 30), (screen.Buckets[10].Software.TotalMinutes, screen.Buckets[10].Games.TotalMinutes));
        Assert.All(screen.Buckets, b => Assert.InRange(b.Total.TotalMinutes, 0, 60));

        // Ouvertes en même temps, les trois comptent chacune.
        Assert.Equal(8, Compute(PeriodKind.Day, "2026-12-29", CountingMode.Open).Total.TotalHours);
    }

    [Fact]
    public void Le_temps_ajoute_compte_dans_les_deux_temps()
    {
        _manual.Add(new ManualTime(s_celeste.Id, ManualDating.Undated, 3600));

        Assert.All(Enum.GetValues<CountingMode>(), mode => Assert.Equal(1, Compute(new Period(PeriodKind.All, Date("2026-12-01"), Date("2026-12-30")), mode).Total.TotalHours));
    }

    [Fact]
    public void Une_app_relancee_avant_60_secondes_compte_pour_une_session()
    {
        Session(s_celeste, "2026-12-29T10:00", "2026-12-29T11:00");
        _sessions.Add(new SessionTime(99, 1, Utc("2026-12-29T11:00").ToUnixTimeSeconds() + 59, Utc("2026-12-29T12:00").ToUnixTimeSeconds()));
        Session(s_celeste, "2026-12-29T12:01", "2026-12-29T12:30");

        var week = Compute(PeriodKind.Week, mode: CountingMode.Open);

        Assert.Equal(2, week.Sessions);
        Assert.Equal((3600 * 2) - 59, week.Longest!.Time.TotalSeconds);
    }

    [Fact]
    public void Un_logiciel_ouvert_mais_jamais_utilise_n_est_pas_une_session()
    {
        Session(s_photo, "2026-12-29T09:00", "2026-12-29T17:00");

        var week = Compute(PeriodKind.Week);

        Assert.Equal((0, 0, 0), (week.Sessions, week.Streak, week.Apps.Count));
        Assert.Null(week.Longest);
    }

    [Fact]
    public void Le_temps_ajoute_va_au_bon_endroit()
    {
        _manual.Add(new ManualTime(1, ManualDating.Exact, 3600) { Start = Utc("2026-12-29T23:30").ToUnixTimeSeconds() });
        _manual.Add(new ManualTime(1, ManualDating.Undated, 36_000));
        _manual.Add(new ManualTime(2, ManualDating.Range, 7200) { From = Date("2026-12-27"), To = Date("2026-12-30") });

        var week = Compute(PeriodKind.Week);

        // La période répartie donne une demi-heure par jour : le dimanche 27 est hors de la semaine.
        Assert.Equal([30, 60, 60, 0, 0, 0, 0], week.Buckets.Select(b => b.Total.TotalMinutes));
        Assert.Equal((TimeSpan.Zero, 1, 2), (week.Undated, week.Sessions, week.Streak));

        var all = Compute(new Period(PeriodKind.All, Date("2026-12-01"), Date("2026-12-30")));
        Assert.Equal(TimeSpan.FromHours(10), all.Undated);
        Assert.Equal((11, 2), (all.Games.TotalHours, all.Software.TotalHours));
        Assert.Equal(3, all.Buckets.Sum(b => b.Total.TotalHours));
        Assert.Equal(TimeSpan.FromHours(11), all.Apps[0].Time);

        // Le temps non daté ne gonfle pas la moyenne.
        Assert.Equal(TimeSpan.FromMinutes(6), all.AveragePerDay);
    }

    [Theory]
    [InlineData(PeriodKind.Custom, 1, BucketUnit.Hour)]
    [InlineData(PeriodKind.Custom, 31, BucketUnit.Day)]
    [InlineData(PeriodKind.Custom, 32, BucketUnit.Week)]
    [InlineData(PeriodKind.Custom, 180, BucketUnit.Week)]
    [InlineData(PeriodKind.Custom, 181, BucketUnit.Month)]
    [InlineData(PeriodKind.All, 40, BucketUnit.Week)]
    [InlineData(PeriodKind.All, 400, BucketUnit.Month)]
    [InlineData(PeriodKind.All, 1500, BucketUnit.Year)]
    public void Le_graphique_choisit_des_barres_lisibles(PeriodKind kind, int days, BucketUnit unit) =>
        Assert.Equal(unit, StatsService.UnitOf(new Period(kind, Date("2024-01-10"), Date("2024-01-10").AddDays(days - 1))));

    [Fact]
    public void Chaque_barre_commence_au_bon_jour()
    {
        Session(s_celeste, "2026-01-01T00:00", "2027-01-01T00:00");

        var year = Compute(PeriodKind.Year);
        Assert.Equal(Enumerable.Range(1, 12), year.Buckets.Select(b => b.Start.Month));
        Assert.Equal([744, 672, 743], year.Buckets.Take(3).Select(b => b.Total.TotalHours));

        // Une première semaine incomplète, puis des lundis.
        var weeks = Compute(new Period(PeriodKind.Custom, Date("2026-10-01"), Date("2026-11-15")));
        Assert.Equal([1, 5, 12, 19, 26, 2, 9], weeks.Buckets.Select(b => b.Start.Day));
        Assert.Equal(weeks.Total.TotalSeconds, weeks.Buckets.Sum(b => b.Total.TotalSeconds));

        // Le même découpage avec des dimanches : les barres changent, pas le total.
        var sundays = Compute(weeks.Period, weekStart: DayOfWeek.Sunday);
        Assert.Equal([1, 4, 11, 18, 25, 1, 8, 15], sundays.Buckets.Select(b => b.Start.Day));
        Assert.Equal(weeks.Total, sundays.Total);
    }

    [Fact]
    public void Un_filtre_ne_garde_que_ce_qui_est_demande()
    {
        Session(s_celeste, "2026-12-29T10:00", "2026-12-29T12:00");
        Session(s_photo, "2026-12-29T10:00", "2026-12-29T12:00", ("2026-12-29T10:00", "2026-12-29T11:00"));
        Session(s_photo, "2026-12-22T10:00", "2026-12-22T12:00", ("2026-12-22T10:00", "2026-12-22T10:20"));

        Assert.Equal(2, Compute(PeriodKind.Week, filter: new StatsFilter(Software: false)).Total.TotalHours);
        Assert.Equal(1, Compute(PeriodKind.Week, filter: new StatsFilter(Software: true)).Total.TotalHours);

        var one = Compute(PeriodKind.Week, filter: new StatsFilter(new HashSet<long> { 2 }));
        Assert.Equal((60, 20), (one.Total.TotalMinutes, one.Previous!.Value.TotalMinutes));
        Assert.Equal(0, Compute(PeriodKind.Week, filter: new StatsFilter(new HashSet<long>())).Total.TotalHours);
    }

    [Fact]
    public void Une_app_dans_deux_groupes_compte_dans_les_deux()
    {
        Session(s_celeste, "2026-12-29T10:00", "2026-12-29T12:00");
        Session(s_photo, "2026-12-29T13:00", "2026-12-29T14:00", ("2026-12-29T13:00", "2026-12-29T14:00"));

        var groups = Compute(PeriodKind.Week).By(
        [
            new AppGroup(1, "Art", new HashSet<long> { 2, 77 }),
            new AppGroup(2, "Tout", new HashSet<long> { 1, 2 }),
            new AppGroup(3, "Vide", new HashSet<long>()),
        ]);

        Assert.Equal([("Tout", 3.0), ("Art", 1), ("Vide", 0)], groups.Select(g => (g.Group.Name, g.Time.TotalHours)));
        Assert.Equal((2, 1), (groups[0].Games.TotalHours, groups[0].Software.TotalHours));
        Assert.Equal(["Celeste", "Photo"], groups[0].Apps.Select(a => a.App.Name));
    }

    private StatsResult Compute(PeriodKind kind, string? day = null, CountingMode mode = CountingMode.Active, StatsFilter? filter = null) =>
        Compute(Period.Containing(kind, Date(day ?? "2026-12-30")), mode, filter);

    private StatsResult Compute(
        Period period, CountingMode mode = CountingMode.Active, StatsFilter? filter = null, DayOfWeek weekStart = DayOfWeek.Monday)
    {
        var apps = new[] { s_celeste, s_photo, s_menu }.ToDictionary(a => a.Id);
        var data = new StatsData(apps, mode, [.. _sessions.OrderBy(s => s.AppId).ThenBy(s => s.Start)], _active, _manual);
        return StatsService.Compute(data, period, _now, s_montreal, filter, weekStart);
    }

    /// <summary>Un jeu est au premier plan tant qu'il est ouvert, sauf si ses plages sont données.</summary>
    private void Session(TrackedApp app, string start, string end, params (string Start, string End)[] active)
    {
        active = active is [] && app.Kind != AppKind.Software ? [(start, end)] : active;
        var id = _sessions.Count + 1;
        _sessions.Add(new SessionTime(id, app.Id, Utc(start).ToUnixTimeSeconds(), Utc(end).ToUnixTimeSeconds()));
        _active.AddRange(active.Select(a => new ActiveTime(id, Utc(a.Start).ToUnixTimeSeconds(), Utc(a.End).ToUnixTimeSeconds())));
    }

    private static DateOnly Date(string text) => DateOnly.Parse(text, CultureInfo.InvariantCulture);

    private static DateTimeOffset Utc(string local) => Interval.ToUtc(DateTime.Parse(local, CultureInfo.InvariantCulture), s_montreal);
}
