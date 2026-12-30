using System.Globalization;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.Tests.Statistics;

public class DayTimelineTests
{
    private static readonly TimeZoneInfo s_montreal = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");

    private static readonly TrackedApp s_game = new(1, AppKind.Game, "Jeu", AppStatus.Tracked, null);
    private static readonly TrackedApp s_photo = new(2, AppKind.Software, "Photo", AppStatus.Tracked, null);
    private static readonly TrackedApp s_chat = new(3, AppKind.Software, "Messages", AppStatus.Tracked, null);

    private readonly List<FrontTime> _times = [];

    [Fact]
    public void Chaque_app_a_son_bloc_et_une_pause_laisse_un_trou()
    {
        Front(s_photo, "09:02", "10:30");
        Front(s_game, "10:30", "11:00");
        Front(s_game, "13:15", "14:00");

        Assert.Equal(["Photo 09:02-10:30 88", "Jeu 10:30-11:00 30", "Jeu 13:15-14:00 45"], Blocks());
    }

    [Fact]
    public void Un_coup_d_oeil_a_une_autre_app_ne_coupe_pas_le_bloc_mais_son_temps_est_dit()
    {
        Front(s_photo, "09:00", "09:31");
        Front(s_chat, "09:31", "09:33");
        Front(s_photo, "09:33", "10:00");

        Assert.Equal(["Photo 09:00-10:00 58 +2"], Blocks());
    }

    [Fact]
    public void Changer_sans_cesse_de_fenetre_ne_laisse_aucun_faux_trou()
    {
        // Une minute de photo, trente secondes de messages, pendant une heure.
        for (var i = 0; i < 40; i++)
        {
            var start = At("09:00").AddSeconds(i * 90);
            _times.Add(new FrontTime(s_photo, new(start, start.AddSeconds(60))));
            _times.Add(new FrontTime(s_chat, new(start.AddSeconds(60), start.AddSeconds(90))));
        }

        Assert.Equal(["Photo 09:00-10:00 40 +20"], Blocks());
    }

    [Fact]
    public void Une_pause_de_moins_de_cinq_minutes_ne_se_voit_pas()
    {
        Front(s_game, "20:00", "20:42");
        Front(s_game, "20:46", "21:00");
        Front(s_game, "21:05", "21:30");

        Assert.Equal(["Jeu 20:00-21:00 56", "Jeu 21:05-21:30 25"], Blocks());
    }

    [Fact]
    public void Un_usage_tres_court_garde_sa_vraie_duree()
    {
        Front(s_chat, "08:01", "08:02");

        Assert.Equal(["Messages 08:01-08:02 1"], Blocks());
    }

    [Fact]
    public void Une_session_qui_passe_minuit_est_coupee_au_jour()
    {
        Front(s_game, "22:00", "26:00");

        Assert.Equal(["Jeu 22:00-00:00 120"], Blocks());
        Assert.Equal(["Jeu 00:00-02:00 120"], Blocks("2026-12-30"));
        Assert.Empty(Blocks("2026-12-31"));
    }

    [Fact]
    public void Le_temps_ajoute_a_la_main_ne_cache_jamais_ce_que_redtime_a_vu()
    {
        Front(s_game, "20:00", "22:00", isAdded: true);
        Front(s_photo, "21:00", "21:10");

        Assert.Equal(["Jeu 20:00-21:00 60 ajouté", "Photo 21:00-21:10 10", "Jeu 21:10-22:00 50 ajouté"], Blocks());
    }

    [Theory]
    [InlineData("2027-03-14", 23)]
    [InlineData("2027-11-07", 25)]
    public void Un_jour_de_changement_d_heure_est_couvert_en_entier(string date, int hours)
    {
        var day = Interval.ForDay(DateOnly.Parse(date, CultureInfo.InvariantCulture), s_montreal);
        var block = Assert.Single(DayTimeline.From([new FrontTime(s_game, new(day.Start.AddHours(-3), day.End.AddHours(3)))], day));

        Assert.Equal((day, TimeSpan.FromHours(hours)), (block.Span, block.Time));
    }

    [Fact]
    public void Tout_le_temps_devant_se_retrouve_dans_la_frise()
    {
        // Une journée au hasard, mais toujours la même : une seule app devant à la fois.
        var random = new Random(7);
        TrackedApp[] apps = [s_game, s_photo, s_chat];
        for (var at = At("07:13"); at < At("23:00");)
        {
            var end = at.AddSeconds(random.Next(5, 1500));
            _times.Add(new FrontTime(apps[random.Next(3)], new(at, end)));
            at = end.AddSeconds(random.Next(4) == 0 ? random.Next(2400) : 0);
        }

        var day = Day("2026-12-29");
        var blocks = DayTimeline.From(_times, day);

        Assert.Equal(
            _times.Sum(t => t.Time.Clip(day).Duration.TotalSeconds),
            blocks.Sum(b => (b.Time + b.Others).TotalSeconds));
        Assert.All(blocks, b => Assert.True(b.Time + b.Others <= b.Span.Duration));
        Assert.All(blocks.Zip(blocks.Skip(1)), pair => Assert.True(pair.First.Span.End <= pair.Second.Span.Start));
    }

    private static Interval Day(string date) => Interval.ForDay(DateOnly.Parse(date, CultureInfo.InvariantCulture), s_montreal);

    /// <param name="time">« 26:00 » est 2 h le lendemain.</param>
    private static DateTimeOffset At(string time) =>
        Day("2026-12-29").Start.AddMinutes((int.Parse(time[..2], CultureInfo.InvariantCulture) * 60) + int.Parse(time[3..], CultureInfo.InvariantCulture));

    private void Front(TrackedApp app, string start, string end, bool isAdded = false) =>
        _times.Add(new FrontTime(app, new(At(start), At(end)), isAdded));

    private IEnumerable<string> Blocks(string date = "2026-12-29") =>
        DayTimeline.From(_times, Day(date)).Select(b =>
            $"{b.App.Name} {Local(b.Span.Start)}-{Local(b.Span.End)} {b.Time.TotalMinutes}"
            + (b.Others > TimeSpan.Zero ? $" +{b.Others.TotalMinutes}" : string.Empty)
            + (b.IsAdded ? " ajouté" : string.Empty));

    private static string Local(DateTimeOffset time) =>
        TimeZoneInfo.ConvertTime(time, s_montreal).ToString("HH:mm", CultureInfo.InvariantCulture);
}
