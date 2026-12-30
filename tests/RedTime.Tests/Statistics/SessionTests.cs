using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Tests.Tracking;

namespace RedTime.Tests.Statistics;

public class SessionTests
{
    private static readonly TimeZoneInfo s_montreal = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");

    [Fact]
    public void Une_session_qui_passe_minuit_est_partagee_entre_les_deux_jours()
    {
        var before = Interval.ForDay(new DateOnly(2026, 12, 28), s_montreal);
        var after = Interval.ForDay(new DateOnly(2026, 12, 29), s_montreal);
        var midnight = after.Start;
        var session = Session(Simulation.Game, midnight.AddMinutes(-60), midnight.AddMinutes(25));

        Assert.Equal(TimeSpan.FromMinutes(60), session.OpenWithin(before));
        Assert.Equal(TimeSpan.FromMinutes(25), session.OpenWithin(after));
    }

    [Theory]
    [InlineData(2027, 3, 14, 23)]
    [InlineData(2027, 11, 7, 25)]
    [InlineData(2026, 12, 28, 24)]
    public void Un_jour_de_changement_d_heure_a_la_bonne_duree(int year, int month, int day, int hours) =>
        Assert.Equal(TimeSpan.FromHours(hours), Interval.ForDay(new DateOnly(year, month, day), s_montreal).Duration);

    [Fact]
    public void Une_session_garde_ses_deux_temps()
    {
        var start = Simulation.Origin;
        var range = new Interval(start, start.AddDays(1));
        var session = Session(Simulation.Game, start, start.AddHours(1), new Interval(start.AddMinutes(10), start.AddMinutes(25)));

        Assert.Equal(TimeSpan.FromHours(1), session.OpenWithin(range));
        Assert.Equal(TimeSpan.FromMinutes(15), session.ActiveWithin(range));
    }

    [Fact]
    public void Un_logiciel_ouvert_toute_la_journee_n_est_signale_que_s_il_est_reste_devant()
    {
        var start = Simulation.Origin;
        var end = start.AddHours(13);

        Assert.True(IsSuspicious(Simulation.Game));
        Assert.False(IsSuspicious(Simulation.Software));
        Assert.True(IsSuspicious(Simulation.Software, new Interval(start, end)));

        bool IsSuspicious(TrackedApp app, params Interval[] active) =>
            Assert.Single(SessionGroup.From([Session(app, start, end, active)])).IsSuspicious;
    }

    [Fact]
    public void Une_app_relancee_avant_60_secondes_continue_la_meme_session_sans_compter_le_trou()
    {
        var start = Simulation.Origin;
        var range = new Interval(start, start.AddDays(1));
        var groups = SessionGroup.From(
        [
            Session(Simulation.Game, start, start.AddSeconds(100)),
            Session(Simulation.Game, start.AddSeconds(159), start.AddSeconds(200)),
            Session(Simulation.Game, start.AddSeconds(260), start.AddSeconds(300)),
        ]);

        Assert.Equal([40, 141], groups.Select(g => g.OpenWithin(range).TotalSeconds));
        Assert.Equal(new Interval(start, start.AddSeconds(200)), groups[1].Span);
    }

    [Fact]
    public void Deux_apps_differentes_ne_sont_jamais_regroupees()
    {
        var start = Simulation.Origin;

        Assert.Equal(2, SessionGroup.From(
        [
            Session(Simulation.Game, start, start.AddSeconds(100)),
            Session(Simulation.Software, start.AddSeconds(110), start.AddSeconds(200)),
        ]).Count);
    }

    [Theory]
    [InlineData(0, "0 s", "0:00:00")]
    [InlineData(59.9, "59 s", "0:00:59")]
    [InlineData(60, "1 min", "0:01:00")]
    [InlineData(3599, "59 min", "0:59:59")]
    [InlineData(8048, "2 h 14", "2:14:08")]
    [InlineData(360000, "100 h 00", "100:00:00")]
    public void Les_durees_se_lisent_bien(double seconds, string text, string clock)
    {
        Assert.Equal(text, DurationText.Compact(TimeSpan.FromSeconds(seconds), french: true));
        Assert.Equal(clock, DurationText.Stopwatch(TimeSpan.FromSeconds(seconds)));
    }

    private static SessionRecord Session(TrackedApp app, DateTimeOffset start, DateTimeOffset end, params Interval[] active) =>
        new(app, new Interval(start, end), active, false, false);
}
