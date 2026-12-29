using RedTime.Core.Statistics;

namespace RedTime.Tests.Statistics;

public class PeriodTests
{
    private static readonly TimeZoneInfo s_montreal = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");

    [Theory]
    [InlineData(PeriodKind.Day, "2026-12-30", "2026-12-30", "2026-12-30")]
    [InlineData(PeriodKind.Week, "2026-12-30", "2026-12-28", "2027-01-03")]
    [InlineData(PeriodKind.Week, "2026-12-28", "2026-12-28", "2027-01-03")]
    [InlineData(PeriodKind.Week, "2027-01-03", "2026-12-28", "2027-01-03")]
    [InlineData(PeriodKind.Month, "2028-02-10", "2028-02-01", "2028-02-29")]
    [InlineData(PeriodKind.Year, "2026-12-30", "2026-01-01", "2026-12-31")]
    public void Une_periode_contient_les_bons_jours(PeriodKind kind, string day, string first, string last) =>
        Assert.Equal(new Period(kind, Date(first), Date(last)), Period.Containing(kind, Date(day)));

    // Le 30 décembre 2026 est un mercredi.
    [Theory]
    [InlineData(DayOfWeek.Sunday, "2026-12-30", "2026-12-27")]
    [InlineData(DayOfWeek.Sunday, "2026-12-27", "2026-12-27")]
    [InlineData(DayOfWeek.Sunday, "2027-01-02", "2026-12-27")]
    [InlineData(DayOfWeek.Saturday, "2026-12-30", "2026-12-26")]
    [InlineData(DayOfWeek.Saturday, "2027-01-02", "2027-01-02")]
    public void La_semaine_commence_au_jour_choisi(DayOfWeek start, string day, string first)
    {
        var week = Period.Containing(PeriodKind.Week, Date(day), start);

        Assert.Equal(new Period(PeriodKind.Week, Date(first), Date(first).AddDays(6)), week);
        Assert.Equal(Date(first).AddDays(-7), week.Shift(-1).First);
    }

    [Theory]
    [InlineData(PeriodKind.Week, "2026-12-30", "2026-12-21", "2026-12-27")]
    [InlineData(PeriodKind.Month, "2026-03-31", "2026-02-01", "2026-02-28")]
    [InlineData(PeriodKind.Year, "2026-12-30", "2025-01-01", "2025-12-31")]
    public void La_periode_precedente_est_de_meme_nature(PeriodKind kind, string day, string first, string last)
    {
        var period = Period.Containing(kind, Date(day));

        Assert.Equal(new Period(kind, Date(first), Date(last)), period.Shift(-1));
        Assert.Equal(period, period.Shift(-1).Shift(1));
    }

    [Fact]
    public void Une_periode_personnalisee_avance_de_sa_propre_longueur()
    {
        var period = new Period(PeriodKind.Custom, Date("2026-12-10"), Date("2026-12-19"));

        Assert.Equal(new Period(PeriodKind.Custom, Date("2026-11-30"), Date("2026-12-09")), period.Shift(-1));
    }

    [Theory]
    [InlineData(PeriodKind.Day, "2026-12-30T15:00", "2026-12-29T00:00", "2026-12-29T15:00")]
    [InlineData(PeriodKind.Week, "2026-12-30T15:00", "2026-12-21T00:00", "2026-12-23T15:00")]
    [InlineData(PeriodKind.Month, "2026-12-30T15:00", "2026-11-01T00:00", "2026-11-30T15:00")]
    [InlineData(PeriodKind.Month, "2026-03-30T15:00", "2026-02-01T00:00", "2026-02-28T15:00")]
    [InlineData(PeriodKind.Year, "2026-12-30T15:00", "2025-01-01T00:00", "2025-12-30T15:00")]
    public void Une_periode_en_cours_se_compare_a_la_meme_portion(PeriodKind kind, string now, string start, string end)
    {
        var local = DateTime.Parse(now, System.Globalization.CultureInfo.InvariantCulture);
        var period = Period.Containing(kind, DateOnly.FromDateTime(local));

        Assert.Equal(new Interval(Utc(start), Utc(end)), period.PreviousPortion(Interval.ToUtc(local, s_montreal), s_montreal));
    }

    [Fact]
    public void Une_periode_finie_se_compare_a_toute_la_precedente()
    {
        var november = Period.Containing(PeriodKind.Month, Date("2026-11-15"));

        Assert.Equal(
            new Interval(Utc("2026-10-01T00:00"), Utc("2026-11-01T00:00")),
            november.PreviousPortion(Utc("2026-12-30T15:00"), s_montreal));
    }

    [Theory]
    [InlineData(1800, "30 min")]
    [InlineData(3600, "1 h")]
    [InlineData(5400, "1 h 30")]
    [InlineData(36_000, "10 h")]
    public void L_axe_du_graphique_ne_repete_pas_la_meme_heure(int seconds, string text) =>
        Assert.Equal(text, DurationText.Axis(seconds));

    [Fact]
    public void Une_heure_sautee_par_le_changement_d_heure_devient_la_suivante() =>
        Assert.Equal(new DateTimeOffset(2027, 3, 14, 7, 0, 0, TimeSpan.Zero), Utc("2027-03-14T02:30"));

    private static DateOnly Date(string text) => DateOnly.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static DateTimeOffset Utc(string local) =>
        Interval.ToUtc(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture), s_montreal);
}
