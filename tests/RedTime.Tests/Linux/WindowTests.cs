using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using RedTime.App;
using RedTime.App.Controls;
using RedTime.App.Dialogs;
using RedTime.App.Pages;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform;
using RedTime.Platform.Storage;

namespace RedTime.Tests.Linux;

/// <summary>La fenêtre sous Linux, dessinée sans écran. Une seule interface existe par programme.</summary>
public sealed partial class WindowTests : IDisposable
{
    private static readonly HeadlessUnitTestSession s_session = HeadlessUnitTestSession.StartNew(typeof(Screenless));

    private readonly TempFolder _temp = new();
    private readonly SqliteConnection _db;

    public WindowTests()
    {
        _db = Database.Open(_temp.File("redtime.db"));

        // Trois apps, dont un logiciel, avec une heure chacune hier, et deux heures ajoutées à la première.
        var yesterday = new DateTimeOffset(DateTime.Today.AddDays(-1).AddHours(9)).ToUnixTimeSeconds();
        Run($"""
            INSERT INTO apps (id, name, kind, status, created_utc) VALUES
                (1, 'Alpha', 'game', 'tracked', {yesterday}), (2, 'Beta', 'software', 'tracked', {yesterday}), (3, 'Gamma', 'game', 'tracked', {yesterday});
            """);
        for (var id = 1; id <= 3; id++)
        {
            var start = yesterday + (id * 7200);
            Run($"""
                INSERT INTO sessions (id, app_id, start_utc, end_utc, last_seen_utc) VALUES ({id}, {id}, {start}, {start + 3600}, {start + 3600});
                INSERT INTO active_spans (session_id, start_utc, end_utc) VALUES ({id}, {start}, {start + 3600});
                """);
        }

        new ManualEntryStore(_db).Add(new ManualTime(1, ManualDating.Exact, 7200) { Start = yesterday + 30000 });
    }

    public void Dispose()
    {
        _db.Dispose();
        _temp.Dispose();
    }

    [Theory]
    [InlineData(AnimationLevel.None)]
    [InlineData(AnimationLevel.All)]
    public Task Chaque_page_s_ouvre_et_se_dessine(AnimationLevel level) => InWindow(level, (window, services) =>
    {
        for (var page = 0; page < 7; page++)
        {
            window.OpenPage(page);
            Settle();
            Assert.True(Colors(window) > 20, $"La page {page} est vide.");
        }

        window.OpenApp(1);
        Settle();
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Alpha" && t.IsEffectivelyVisible);
        Assert.Contains(window.GetVisualDescendants().OfType<BarChart>(), c => c.IsEffectivelyVisible);
        window.GoBack();
        window.OpenGroup(services.Groups.Create("Essai", [1, 2])!.Value);
        Settle();
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Essai");
    });

    [Fact]
    public Task Ouvrir_les_reglages_ne_change_aucun_reglage() => InWindow(AnimationLevel.None, (window, _) =>
    {
        Run("INSERT INTO settings (key, value) VALUES ('language', 'fr') ON CONFLICT(key) DO UPDATE SET value = 'fr'");
        var before = Settings();
        window.OpenPage(6);
        Settle();
        window.OpenPage(0);
        Settle();
        Assert.Equal(before, Settings());
    });

    [Fact]
    public Task La_pause_sans_clavier_ni_souris_peut_etre_enlevee() => InWindow(AnimationLevel.None, (window, services) =>
    {
        services.Settings.SetIdleThreshold(null);
        window.OpenPage(6);
        Settle();
        var delays = window.GetVisualDescendants().OfType<ComboBox>().Single(c => c.ItemsSource is Choice<int>[]);
        Assert.Equal(Strings.IdleNever, delays.SelectedItem?.ToString());
        Assert.Null(services.Settings.GetIdleThreshold());

        delays.SelectedIndex = 0;
        Settle();
        Assert.Equal(TimeSpan.FromMinutes(1), services.Settings.GetIdleThreshold());

        delays.SelectedIndex = delays.ItemCount - 1;
        Settle();
        Assert.Null(services.Settings.GetIdleThreshold());
    });

    [Fact]
    public Task K_et_L_agissent_sur_l_app_pointee() => InWindow(AnimationLevel.None, (window, services) =>
    {
        window.OpenPage(1);
        Settle();
        var card = window.GetVisualDescendants().OfType<Button>().First(b => b is { DataContext: IAppItem { AppId: 2 }, IsEffectivelyVisible: true } && b.Classes.Contains("CardButton"));
        window.MouseMove(card.TranslatePoint(new Point(20, 20), window)!.Value);
        window.KeyPressQwerty(PhysicalKey.L, RawInputModifiers.None);
        Settle();
        Assert.Equal([2], services.Apps.List(AppStatus.Ignored).Select(a => a.Id));

        window.OpenPage(5);
        Settle();
        var row = window.GetVisualDescendants().OfType<Control>().First(c => c is { DataContext: IAppItem { AppId: 2 }, IsEffectivelyVisible: true });
        window.MouseMove(row.TranslatePoint(new Point(20, 10), window)!.Value);
        window.KeyPressQwerty(PhysicalKey.K, RawInputModifiers.None);
        Assert.Empty(services.Apps.List(AppStatus.Ignored));
    });

    [Fact]
    public Task Le_bouton_Ignorer_n_ouvre_pas_la_fiche() => InWindow(AnimationLevel.None, (window, services) =>
    {
        window.OpenPage(1);
        Settle();
        var button = window.GetVisualDescendants().OfType<IgnoreButton>().First(b => b.IsEffectivelyVisible);
        Click(window, button);
        Assert.Single(services.Apps.List(AppStatus.Ignored));
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<AppView>(), v => v.IsEffectivelyVisible);
    });

    [Fact]
    public Task Une_question_attend_la_reponse() => InWindow(AnimationLevel.None, (window, _) =>
    {
        Assert.False(Answer(PhysicalKey.Escape));
        Assert.True(Answer(null));

        bool Answer(PhysicalKey? key)
        {
            Dispatcher.UIThread.Post(
                () =>
                {
                    var dialog = window.OwnedWindows.OfType<ConfirmDialog>().Single();
                    Settle();
                    if (key is { } pressed)
                    {
                        dialog.KeyPressQwerty(pressed, RawInputModifiers.None);
                    }
                    else
                    {
                        Click(dialog, dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "Effacer"));
                    }
                },
                DispatcherPriority.Background);
            return ConfirmDialog.Ask("Effacer ?", "Pour de bon.", "Effacer");
        }
    });

    [Fact]
    public Task Le_bilan_s_enregistre_en_image() => InWindow(AnimationLevel.None, (_, services) =>
    {
        var year = new YearPage(services);
        year.Refresh();
        var path = _temp.File("bilan.png");
        YearCard.Save(year, path);
        using var image = new Bitmap(path);
        Assert.Equal(new PixelSize(1200, 1500), image.PixelSize);
    });

    [Fact]
    public Task Chaque_icone_demandee_est_dessinee() => InWindow(AnimationLevel.None, (window, _) =>
    {
        for (var page = 0; page < 7; page++)
        {
            window.OpenPage(page);
            Settle();
            foreach (var icon in window.GetVisualDescendants().OfType<Icon>().Where(i => i.Glyph is { Length: > 0 }))
            {
                Assert.Contains(icon.Glyph![0], Icon.Known);
            }
        }
    });

    [Fact]
    public void Les_deux_fenetres_ont_les_memes_couleurs()
    {
        var windows = Read("Palette.xaml");
        Assert.True(windows.Count > 10);
        Assert.Equal(windows, Read("Palette.axaml"));

        static SortedDictionary<string, string> Read(string file) => new(
            Brush().Matches(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Theme", file))).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value),
            StringComparer.Ordinal);
    }

    [GeneratedRegex("<SolidColorBrush x:Key=\"(\\w+)\" Color=\"(#\\w+)\"")]
    private static partial Regex Brush();

    private Task InWindow(AnimationLevel level, Action<MainWindow, AppServices> act) => s_session.Dispatch(
        () =>
        {
            var services = new AppServices(DataFolder.Open(_temp.File("")), _db);
            Motion.Level = level;
            var window = new MainWindow(services, () => { }) { Width = 1100, Height = 760 };
            Shell.Main = window;
            try
            {
                window.Show();
                Settle();
                act(window, services);
            }
            finally
            {
                window.Close();
                Shell.Main = null;
            }
        },
        TestContext.Current.CancellationToken);

    private static void Settle()
    {
        for (var i = 0; i < 5; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private static void Click(TopLevel window, Control target)
    {
        var at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Settle();
    }

    /// <summary>Nombre de couleurs différentes à l'écran : une page qui n'a rien dessiné n'en a que quelques-unes.</summary>
    private static int Colors(MainWindow window)
    {
        using var frame = window.CaptureRenderedFrame()!;
        using var pixels = frame.Lock();
        var all = new int[pixels.RowBytes / 4 * pixels.Size.Height];
        System.Runtime.InteropServices.Marshal.Copy(pixels.Address, all, 0, all.Length);
        return all.Distinct().Count();
    }

    private void Run(string sql)
    {
        using var command = _db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private List<string> Settings()
    {
        using var command = _db.CreateCommand();
        command.CommandText = "SELECT key || '=' || COALESCE(value, '') FROM settings ORDER BY key";
        using var reader = command.ExecuteReader();
        var all = new List<string>();
        while (reader.Read())
        {
            all.Add(reader.GetString(0));
        }

        return all;
    }

    private static class Screenless
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<RedTime.App.App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
