using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform;
using RedTime.Platform.Storage;

namespace RedTime.Tests.Storage;

/// <summary>Sauvegardes, restauration, export et démarrage avec Windows.</summary>
public sealed class BackupTests : IDisposable
{
    private static readonly DateOnly s_day = new(2026, 12, 28);
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");

    private readonly TempFolder _temp = new();

    private string Db => _temp.File("redtime.db");

    private string Folder => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Db))!, "sauvegardes");

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Une_seule_copie_par_jour_et_aucune_si_rien_n_a_change()
    {
        using var db = Database.Open(Db);
        Add(db, "Un");

        Assert.True(Backups.MakeDaily(db, Db, s_day));
        Add(db, "Deux");
        Assert.False(Backups.MakeDaily(db, Db, s_day));
        Assert.True(Backups.MakeDaily(db, Db, s_day.AddDays(1)));

        // La copie est plus récente que le dernier changement : le lendemain n'écrit rien.
        foreach (var file in Directory.GetFiles(Folder))
        {
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
        }

        Assert.False(Backups.MakeDaily(db, Db, s_day.AddDays(2)));
        Assert.Equal(2, Backups.List(Db).Count);
    }

    /// <summary>L'heure de Windows avance par petits bonds : deux écritures de suite portent souvent la même.</summary>
    [Fact]
    public void Un_changement_date_du_meme_instant_que_la_copie_n_est_pas_perdu()
    {
        using var db = Database.Open(Db);
        Add(db, "Un");
        Assert.True(Backups.MakeDaily(db, Db, s_day));
        Add(db, "Deux");
        File.SetLastWriteTimeUtc(Directory.GetFiles(Folder).Single(), File.GetLastWriteTimeUtc($"{Db}-wal"));

        Assert.True(Backups.MakeDaily(db, Db, s_day.AddDays(1)));
    }

    [Fact]
    public void Seules_les_14_dernieres_copies_du_jour_sont_gardees()
    {
        using var db = Database.Open(Db);
        Directory.CreateDirectory(Folder);
        for (var i = 1; i <= 20; i++)
        {
            var file = Path.Combine(Folder, string.Create(CultureInfo.InvariantCulture, $"redtime-{s_day.AddDays(-i):yyyy-MM-dd}.db"));
            File.WriteAllText(file, "x");
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-i));
        }

        File.WriteAllText(Path.Combine(Folder, "redtime-avant-schema-3.db"), "x");
        File.WriteAllText(Path.Combine(Folder, "notes de l'utilisateur.txt"), "x");
        Add(db, "Un");

        Assert.True(Backups.MakeDaily(db, Db, s_day));

        var names = Directory.GetFiles(Folder).Select(Path.GetFileName).ToList();
        Assert.Equal(Backups.DailyKept + 2, names.Count);
        Assert.Contains("redtime-2026-12-28.db", names);
        Assert.Contains("redtime-2026-12-15.db", names);
        Assert.DoesNotContain("redtime-2026-12-14.db", names);
        Assert.Contains("notes de l'utilisateur.txt", names);
    }

    [Fact]
    public void Une_restauration_redonne_les_memes_totaux_et_s_annule()
    {
        using (var db = Database.Open(Db))
        {
            Add(db, "Avant");
            Backups.MakeDaily(db, Db, s_day);
            Add(db, "Après");
        }

        Backups.Restore(Db, "redtime-2026-12-28.db");
        Assert.Equal(["Avant"], Names());

        var kept = Assert.Single(Backups.List(Db), b => b.Kind == BackupKind.BeforeRestore);
        Assert.Equal(kept, Backups.List(Db)[0]);
        Backups.Restore(Db, kept.Name);
        Assert.Equal(["Après", "Avant"], Names());
    }

    [Fact]
    public void Une_copie_inutilisable_ne_touche_pas_aux_donnees()
    {
        using (var db = Database.Open(Db))
        {
            Add(db, "Précieux");
        }

        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "redtime-2026-01-01.db"), new string('x', 5000));
        using (var newer = Database.Open(_temp.File("plus-recente.db")))
        {
            using var command = new SqliteCommand("PRAGMA user_version = 999", newer);
            command.ExecuteNonQuery();
        }

        File.Move(_temp.File("plus-recente.db"), Path.Combine(Folder, "redtime-2026-01-02.db"));

        Assert.ThrowsAny<SqliteException>(() => Backups.Restore(Db, "redtime-2026-01-01.db"));
        Assert.Throws<InvalidDataException>(() => Backups.Restore(Db, "redtime-2026-01-02.db"));
        Assert.ThrowsAny<Exception>(() => Backups.Restore(Db, "absente.db"));
        Assert.Equal(["Précieux"], Names());
        Assert.DoesNotContain(Directory.GetFiles(Path.GetDirectoryName(Db)!), f => f.EndsWith(".restauration", StringComparison.Ordinal));
    }

    [Fact]
    public void Une_base_encore_ouverte_n_est_pas_remplacee()
    {
        using var db = Database.Open(Db);
        Add(db, "Un");
        Backups.MakeDaily(db, Db, s_day);
        Add(db, "Deux");

        Assert.ThrowsAny<IOException>(() => Backups.Restore(Db, "redtime-2026-12-28.db", TimeSpan.FromMilliseconds(200)));

        Assert.Equal(["Deux", "Un"], new AppEditor(db).List(AppStatus.Tracked).Select(a => a.Name).Order());
    }

    [Fact]
    public void Un_export_csv_contient_tout_le_temps_suivi()
    {
        using var db = Database.Open(Db);
        Fill(db);
        var words = new ExportWords(["App", "Type", "Émulateur", "Début", "Fin", "Ouvert", "Actif", "Origine"], "Jeu", "Logiciel", "Émulateur", "Mesuré", "Ajouté", "Steam");
        using var stream = new MemoryStream();

        new Exporter(db, s_zone).WriteCsv(stream, words, CultureInfo.GetCultureInfo("fr-CA"));

        Assert.Equal(
            [
                "\uFEFFApp;Type;Émulateur;Début;Fin;Ouvert;Actif;Origine",
                "\"Course; \"\"Turbo\"\"\";Jeu;;;;100;100;Ajouté",
                "'=SOMME(A1);Logiciel;;2026-12-01;2026-12-10;2;2;Ajouté",
                "\"Course; \"\"Turbo\"\"\";Jeu;Console;2026-12-28 10:00:00;2026-12-28 11:30:00;1,5;0,25;Mesuré",
            ],
            Encoding.UTF8.GetString(stream.ToArray()).TrimEnd().Split("\r\n").Order(StringComparer.Ordinal).OrderBy(l => l.Contains("2026-12-28") ? 3 : l.Contains("2026") ? 2 : l.Contains("100") ? 1 : 0));
    }

    [Fact]
    public void Un_export_json_se_relit()
    {
        using var db = Database.Open(Db);
        Fill(db);
        new GroupStore(db).Create("Soirées", [1]);
        using var stream = new MemoryStream();

        new Exporter(db, s_zone).WriteJson(stream);

        var root = JsonDocument.Parse(stream.ToArray()).RootElement;
        Assert.Equal("Soirées", root.GetProperty("groups")[0].GetProperty("name").GetString());
        var entries = root.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(3, entries.Count);
        var session = entries.Single(e => e.GetProperty("source").GetString() == "measured");
        Assert.Equal(("Console", 5400, 900), (session.GetProperty("emulator").GetString(), session.GetProperty("openSeconds").GetInt32(), session.GetProperty("activeSeconds").GetInt32()));
    }

    [Fact]
    public void Le_demarrage_avec_windows_se_regle_dans_le_registre()
    {
        // Une clé à part : le vrai démarrage de l'ordinateur n'est jamais touché par un test.
        var root = $@"Software\RedTime.Tests\{Guid.NewGuid():N}";
        try
        {
            var entry = new StartupEntry(@"C:\Mes jeux\RedTime.exe", root);
            Assert.False(entry.IsEnabled);

            entry.Set(true);
            Assert.True(entry.IsEnabled);
            Assert.False(new StartupEntry(@"D:\Autre\RedTime.exe", root).IsEnabled);
            using (var run = Registry.CurrentUser.OpenSubKey($@"{root}\Run")!)
            {
                Assert.Equal("\"C:\\Mes jeux\\RedTime.exe\" --background", run.GetValue("RedTime"));
            }

            // L'utilisateur l'a désactivé dans les paramètres de Windows.
            using (var approved = Registry.CurrentUser.CreateSubKey($@"{root}\Explorer\StartupApproved\Run"))
            {
                approved.SetValue("RedTime", new byte[] { 3, 0, 0, 0 });
            }

            Assert.False(entry.IsEnabled);
            entry.Set(true);
            Assert.True(entry.IsEnabled);
            entry.Set(false);
            Assert.False(entry.IsEnabled);

            // Avec la fenêtre : la même commande, sans « --background ».
            entry.Set(true, opensWindow: true);
            Assert.Equal((true, true), (entry.IsEnabled, entry.OpensWindow));
            Assert.False(new StartupEntry(@"D:\Autre\RedTime.exe", root).OpensWindow);
            using (var run = Registry.CurrentUser.OpenSubKey($@"{root}\Run")!)
            {
                Assert.Equal("\"C:\\Mes jeux\\RedTime.exe\"", run.GetValue("RedTime"));
            }

            entry.Forget();
            Assert.Equal((false, false), (entry.IsEnabled, entry.OpensWindow));
            entry.Set(true, opensWindow: true);
            entry.Set(true);
            Assert.Equal((true, false), (entry.IsEnabled, entry.OpensWindow));

            // Désinstaller une copie ne touche pas au démarrage d'une autre.
            entry.Set(true);
            new StartupEntry(@"D:\Autre\RedTime.exe", root).Forget();
            Assert.True(entry.IsEnabled);
            entry.Forget();
            Assert.False(entry.IsEnabled);
            entry.Forget();
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(root, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void Le_mode_essentiel_se_retrouve_a_la_prochaine_ouverture()
    {
        using var db = Database.Open(Db);
        Assert.False(new SettingsStore(db).IsEssential());

        new SettingsStore(db).SetEssential(true);
        Assert.True(new SettingsStore(db).IsEssential());

        new SettingsStore(db).SetEssential(false);
        Assert.False(new SettingsStore(db).IsEssential());
    }

    [Fact]
    public void Les_reglages_de_pause_se_relisent()
    {
        using var db = Database.Open(Db);
        var settings = new SettingsStore(db);
        Assert.Equal((false, TimeSpan.FromMinutes(5), null), (settings.IsPaused(), settings.GetIdleThreshold(), settings.GetRestoreFrom()));

        settings.SetPaused(true);
        settings.SetIdleThreshold(TimeSpan.FromMinutes(15));
        settings.SetRestoreFrom("a.db");
        Assert.Equal((true, TimeSpan.FromMinutes(15), "a.db"), (settings.IsPaused(), settings.GetIdleThreshold(), settings.GetRestoreFrom()));

        settings.SetPaused(false);
        settings.SetRestoreFrom(null);
        Assert.Equal((false, null), (settings.IsPaused(), settings.GetRestoreFrom()));

        settings.SetIdleThreshold(null);
        Assert.Null(settings.GetIdleThreshold());
        settings.SetIdleThreshold(TimeSpan.FromMinutes(1));
        Assert.Equal(TimeSpan.FromMinutes(1), settings.GetIdleThreshold());
    }

    private static void Add(SqliteConnection db, string name) =>
        new AppCatalog(db).Add(new AppDefinition(AppKind.Game, name, null, []));

    private static void Fill(SqliteConnection db)
    {
        var catalog = new AppCatalog(db);
        var game = catalog.Add(new AppDefinition(AppKind.Game, "Course; \"Turbo\"", null, []));
        var tool = catalog.Add(new AppDefinition(AppKind.Software, "=SOMME(A1)", null, []));
        var host = catalog.Add(new AppDefinition(AppKind.Emulator, "Console", null, []));
        new AppEditor(db).Ignore(catalog.Add(new AppDefinition(AppKind.Software, "Ignorée", null, [])).Id);
        var entries = new ManualEntryStore(db);
        entries.Add(new ManualTime(game.Id, ManualDating.Undated, 360_000));
        entries.Add(new ManualTime(tool.Id, ManualDating.Range, 7200) { From = new(2026, 12, 1), To = new(2026, 12, 10) });
        var start = Interval.ToUtc(new DateTime(2026, 12, 28, 10, 0, 0), s_zone).ToUnixTimeSeconds();
        using var command = new SqliteCommand(
            $"""
            INSERT INTO sessions (id, app_id, host_app_id, start_utc, end_utc, last_seen_utc)
            VALUES (1, {game.Id}, {host.Id}, {start}, {start + 5400}, {start + 5400});
            INSERT INTO active_spans (session_id, start_utc, end_utc) VALUES (1, {start}, {start + 900});
            """,
            db);
        command.ExecuteNonQuery();
    }

    private List<string> Names()
    {
        using var db = Database.Open(Db);
        return [.. new AppEditor(db).List(AppStatus.Tracked).Select(a => a.Name).Order(StringComparer.InvariantCulture)];
    }
}
