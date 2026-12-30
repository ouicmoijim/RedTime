using RedTime.Core.Apps;
using RedTime.Core.Tracking;
using static RedTime.Tests.Tracking.Simulation;

namespace RedTime.Tests.Tracking;

public class TrackerEngineTests
{
    [Fact]
    public void Un_jeu_est_compte_de_son_ouverture_a_sa_fermeture()
    {
        var pc = new Simulation().Run(33).Open(Game).Run(600).Close(Game).Run(10);

        Assert.Equal(
            ["SessionOpened 1 @33", "ActiveOpened 1 @33", "ActiveClosed 1 @633", "SessionClosed 1 @633"],
            pc.Log);
    }

    [Fact]
    public void Les_heures_exactes_sont_retenues_meme_si_le_releve_arrive_plus_tard()
    {
        var pc = new Simulation();
        pc.Elapse(3).Open(Game, foreground: false).Elapse(7).Observe();
        pc.Run(60).Elapse(4).Close(Game).Elapse(6).Observe();

        Assert.Equal(["SessionOpened 1 @3", "SessionClosed 1 @74"], pc.Log);
    }

    [Fact]
    public void Sans_heure_de_fin_connue_la_session_se_ferme_au_releve()
    {
        var pc = new Simulation().Open(Game, foreground: false).Run(60).Close(Game, exactTime: false).Run(10);

        Assert.Equal((70, 0), pc.Totals(Game));
    }

    [Fact]
    public void Un_jeu_deja_ouvert_ne_compte_que_depuis_le_demarrage_de_RedTime()
    {
        var launchedLongAgo = new Dictionary<long, RunningApp> { [1] = new(Game, Origin.AddHours(-3)) };
        var engine = new TrackerEngine { IdleThreshold = TimeSpan.FromMinutes(5) };

        var events = engine.Observe(new Observation(
            new ClockReading(Origin, 0), launchedLongAgo, new Dictionary<long, DateTimeOffset?>(), null, TimeSpan.Zero));

        Assert.Equal(new TrackerEvent(TrackerEventType.SessionOpened, 1, Origin), Assert.Single(events));
    }

    [Fact]
    public void Un_jeu_en_arriere_plan_reste_ouvert_mais_pas_actif()
    {
        var pc = new Simulation().Open(Game).Run(100).Focus(null).Run(200).Focus(Game).Run(50).Stop();

        Assert.Equal((350, 150), pc.Totals(Game));
    }

    [Fact]
    public void Deux_apps_ouvertes_comptent_toutes_les_deux()
    {
        var pc = new Simulation().Open(Game).Run(100).Open(Software).Run(100).Stop();

        Assert.Equal((200, 100), pc.Totals(Game));
        Assert.Equal((100, 100), pc.Totals(Software));
    }

    [Fact]
    public void Un_logiciel_inactif_s_arrete_au_dernier_geste_et_non_au_seuil()
    {
        var pc = new Simulation().Open(Software).Run(120).UserLeaves().Run(1000).Stop();

        Assert.Equal((1120, 120), pc.Totals(Software));
    }

    [Fact]
    public void Sans_pause_un_logiciel_compte_tant_qu_il_est_devant()
    {
        var pc = new Simulation().IdleAfter(null).Open(Software).Run(120).UserLeaves().Run(7200).Focus(null).Run(300).Stop();

        Assert.Equal((7620, 7320), pc.Totals(Software));
    }

    [Fact]
    public void Sans_pause_un_ordinateur_verrouille_ou_en_veille_ne_compte_pas()
    {
        var pc = new Simulation().IdleAfter(null).Open(Software).UserLeaves().Run(1000)
            .Pause(PauseReasons.Locked).Elapse(3600).Resume(PauseReasons.Locked).Observe().Run(100)
            .Pause(PauseReasons.Suspended).Elapse(8 * 3600).Resume(PauseReasons.Suspended).Observe().Run(100).Stop();

        Assert.Equal((1200, 1200), pc.Totals(Software));
    }

    [Fact]
    public void Enlever_la_pause_ne_rend_pas_le_temps_deja_ecarte()
    {
        var pc = new Simulation().Open(Software).Run(120).UserLeaves().Run(1000).IdleAfter(null).Run(600).Stop();

        Assert.Equal((1720, 120 + 600), pc.Totals(Software));
    }

    [Fact]
    public void Remettre_la_pause_arrete_un_logiciel_laisse_devant()
    {
        // Changer le réglage demande un geste : l'heure sans y toucher, comptée avant, reste acquise.
        var pc = new Simulation().IdleAfter(null).Open(Software).UserLeaves().Run(3600)
            .UserReturns().Run(10).IdleAfter(TimeSpan.FromMinutes(5)).UserLeaves().Run(600).Stop();

        Assert.Equal((4210, 3610), pc.Totals(Software));
    }

    [Fact]
    public void Une_courte_pause_dans_un_logiciel_compte()
    {
        var pc = new Simulation().Open(Software).Run(120).UserLeaves().Run(290).UserReturns().Run(60).Stop();

        Assert.Equal((470, 470), pc.Totals(Software));
    }

    [Fact]
    public void Au_retour_d_une_longue_pause_le_logiciel_recompte_aussitot()
    {
        // Un geste 3 secondes après un relevé, vu seulement 7 secondes plus tard.
        var pc = new Simulation().Open(Software).Run(120).UserLeaves().Run(1000)
            .UserReturns().Elapse(3).UserLeaves().Elapse(7).Observe().Run(50).Stop();

        Assert.Contains("ActiveOpened 2 @1123", pc.Log);
        Assert.Equal((1180, 120 + 57), pc.Totals(Software));
    }

    [Fact]
    public void Regarder_une_video_sans_rien_toucher_compte()
    {
        var pc = new Simulation().Open(Software).Run(60).Video(true).UserLeaves().Run(7200).Stop();

        Assert.Equal((7260, 7260), pc.Totals(Software));
    }

    [Fact]
    public void Apres_une_video_la_pause_commence_a_sa_fin()
    {
        var pc = new Simulation().Open(Software).Run(60).Video(true).UserLeaves().Run(3600).Video(false).Run(1000).Stop();

        Assert.Equal((4660, 3660), pc.Totals(Software));
    }

    [Fact]
    public void Une_video_lancee_apres_une_pause_recompte_aussitot()
    {
        var pc = new Simulation().Open(Software).Run(60).UserLeaves().Run(1000).Video(true).Run(600).Stop();

        Assert.Equal((1660, 660), pc.Totals(Software));
    }

    [Fact]
    public void Une_video_derriere_ne_compte_que_pour_l_app_devant()
    {
        var pc = new Simulation().Open(Game).Open(Software).Video(true).UserLeaves().Run(1000).Stop();

        Assert.Equal((1000, 0), pc.Totals(Game));
        Assert.Equal((1000, 1000), pc.Totals(Software));
    }

    [Fact]
    public void Un_jeu_n_est_jamais_inactif_car_Windows_ne_voit_pas_les_manettes()
    {
        var pc = new Simulation().Open(Game).UserLeaves().Run(7200).Stop();

        Assert.Equal((7200, 7200), pc.Totals(Game));
    }

    [Fact]
    public void La_veille_annoncee_par_Windows_ne_compte_pas()
    {
        var pc = new Simulation().Open(Game).Run(100)
            .Pause(PauseReasons.Suspended).Elapse(8 * 3600).Resume(PauseReasons.Suspended)
            .Observe().Run(50).Stop();

        Assert.Equal((150, 150), pc.Totals(Game));
    }

    [Fact]
    public void Une_veille_sans_signal_est_devinee_au_trou_entre_deux_releves()
    {
        var pc = new Simulation().Open(Game).Run(100).Elapse(8 * 3600).Observe().Run(50).Stop();

        Assert.Equal((150, 150), pc.Totals(Game));
    }

    [Fact]
    public void Un_releve_un_peu_en_retard_n_est_pas_une_veille()
    {
        var pc = new Simulation().Open(Game).Run(100).Elapse(25).Observe().Run(50).Stop();

        Assert.Equal((175, 175), pc.Totals(Game));
        Assert.Equal(4, pc.Log.Count());
    }

    [Fact]
    public void Une_veille_annulee_ne_bloque_pas_le_suivi()
    {
        var pc = new Simulation().Open(Game).Run(100).Pause(PauseReasons.Suspended).Run(200).Stop();

        Assert.InRange(pc.Totals(Game).Open, 230, 240);
    }

    [Fact]
    public void Le_temps_verrouille_ne_compte_pas()
    {
        var pc = new Simulation().Open(Game).Run(100)
            .Pause(PauseReasons.Locked).Run(600).Resume(PauseReasons.Locked)
            .Observe().Run(50).Stop();

        Assert.Equal((150, 150), pc.Totals(Game));
    }

    [Fact]
    public void Reveil_sur_l_ecran_verrouille_le_suivi_attend_le_deverrouillage()
    {
        var pc = new Simulation().Open(Game).Run(100)
            .Pause(PauseReasons.Locked).Pause(PauseReasons.Suspended).Elapse(3600)
            .Resume(PauseReasons.Suspended).Run(300).Resume(PauseReasons.Locked)
            .Observe().Run(50).Stop();

        Assert.Equal((150, 150), pc.Totals(Game));
    }

    [Fact]
    public void Une_pause_demandee_ne_finit_pas_avec_le_deverrouillage()
    {
        var pc = new Simulation().Open(Game).Run(100)
            .Pause(PauseReasons.User).Run(300)
            .Pause(PauseReasons.Locked).Run(300).Resume(PauseReasons.Locked)
            .Observe().Run(300).Resume(PauseReasons.User)
            .Observe().Run(50).Stop();

        Assert.Equal((150, 150), pc.Totals(Game));
    }

    [Theory]
    [InlineData(-3600)]
    [InlineData(3600)]
    public void Changer_l_heure_de_l_ordinateur_ne_change_pas_les_durees(double seconds)
    {
        var pc = new Simulation().Open(Game).Run(100).ChangeSystemClock(seconds).Run(100).Stop();

        Assert.InRange(pc.Totals(Game).Open, 190, 200);
        Assert.All(Durations(pc), d => Assert.InRange(d, 0, 200));
    }

    [Fact]
    public void Une_petite_correction_de_l_heure_ne_coupe_pas_la_session()
    {
        var pc = new Simulation().Open(Game).Run(100).ChangeSystemClock(-2).Run(100).Stop();

        Assert.Equal(4, pc.Log.Count());
    }

    [Fact]
    public void Un_plantage_coute_moins_de_30_secondes()
    {
        var pc = new Simulation().Open(Game);
        for (var i = 0; i < 100; i++)
        {
            // Pire cas : relevés les plus espacés possibles, avec des changements de fenêtre entre deux.
            pc.Elapse(7).Focus(i % 2 == 0 ? Game : null).Elapse(11).Observe();
        }

        var saved = pc.Events.Select(e => (e.Utc - Origin).TotalSeconds).Prepend(0).Append(pc.Now).ToList();
        Assert.All(saved.Zip(saved.Skip(1), (a, b) => b - a), gap => Assert.InRange(gap, 0, 29.9));
    }

    [Fact]
    public void Les_battements_restent_rares()
    {
        var pc = new Simulation().Run(600);
        Assert.Empty(pc.Events);

        pc.Open(Game).Run(3600);
        Assert.InRange(pc.Events.Count(e => e.Type == TrackerEventType.Heartbeat), 120, 200);
    }

    [Fact]
    public void Une_app_reconnue_apres_coup_compte_depuis_son_lancement()
    {
        var pc = new Simulation().Run(100);
        pc.OpenSince(Game, 20).Run(50).Stop();

        Assert.Equal(["SessionOpened 1 @20", "SessionClosed 1 @150"], pc.Log);
    }

    [Fact]
    public void Une_app_reconnue_apres_coup_ne_compte_pas_la_veille()
    {
        var pc = new Simulation().Run(100)
            .Pause(PauseReasons.Suspended).Elapse(3600).Resume(PauseReasons.Suspended).Observe().Run(100);
        pc.OpenSince(Game, 20).Run(50).Stop();

        Assert.Equal(150, pc.Totals(Game).Open);
    }

    [Fact]
    public void Une_app_fermee_puis_reconnue_autrement_n_est_jamais_comptee_deux_fois()
    {
        var pc = new Simulation().Open(Game, foreground: false).Run(100).Close(Game).Observe().Run(30);
        pc.OpenSince(Game, 0).Run(50).Stop();

        Assert.Equal(180, pc.Totals(Game).Open);
    }

    [Fact]
    public void Un_logiciel_reclasse_en_jeu_ne_devient_plus_inactif()
    {
        var pc = new Simulation().Open(Software).Run(60);
        pc.OpenSince(Software with { Kind = AppKind.Game }, 0).UserLeaves().Run(3600).Stop();

        Assert.Equal((3660, 3660), pc.Totals(Software));
    }

    [Fact]
    public void Quitter_RedTime_ferme_tout()
    {
        var pc = new Simulation().Open(Game).Open(Software).Run(60).Stop();

        Assert.Equal(60, pc.Totals(Game).Open);
        Assert.Equal((60, 60), pc.Totals(Software));
    }

    private static List<double> Durations(Simulation pc)
    {
        var starts = pc.Events.Where(e => e.Type == TrackerEventType.SessionOpened);
        var ends = pc.Events.Where(e => e.Type == TrackerEventType.SessionClosed);
        return starts.Zip(ends, (a, b) => (b.Utc - a.Utc).TotalSeconds).ToList();
    }
}
