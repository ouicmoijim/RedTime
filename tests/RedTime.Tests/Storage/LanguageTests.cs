using Microsoft.Data.Sqlite;
using RedTime.Core;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.Tests.Storage;

/// <summary>La langue vaut pour tout le programme : ces tests ne tournent jamais en même temps que les autres.</summary>
[CollectionDefinition(nameof(LanguageAlone), DisableParallelization = true)]
public sealed class LanguageAlone;

[Collection(nameof(LanguageAlone))]
public sealed class LanguageTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly SqliteConnection _db;

    public LanguageTests() => _db = Database.Open(_temp.File("redtime.db"));

    public void Dispose()
    {
        Language.IsFrench = true;
        _db.Dispose();
        _temp.Dispose();
    }

    [Fact]
    public void Une_nouvelle_installation_suit_la_langue_de_Windows()
    {
        var settings = new SettingsStore(_db);
        Assert.Null(settings.GetLanguage());

        settings.SetLanguage("en");
        settings.ApplyLanguage();
        Assert.False(Language.IsFrench);
        Assert.Equal("Home", Language.Pick("Accueil", "Home"));

        settings.SetLanguage("fr");
        settings.ApplyLanguage();
        Assert.True(Language.IsFrench);

        settings.SetLanguage(null);
        Assert.Null(settings.GetLanguage());
    }

    [Theory]
    [InlineData(38, "38 s")]
    [InlineData(2700, "45 min")]
    [InlineData(7200, "2 h")]
    [InlineData(8048, "2 h 14 min")]
    public void Les_durees_se_lisent_bien_en_anglais(double seconds, string text)
    {
        Language.IsFrench = false;

        Assert.Equal(text, DurationText.Compact(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void La_semaine_commence_le_lundi_sauf_choix_contraire()
    {
        using var folder = new TempFolder();
        using var db = Database.Open(folder.File("redtime.db"));
        var settings = new SettingsStore(db);

        Assert.Equal(DayOfWeek.Monday, settings.GetWeekStart());
        foreach (var day in new[] { DayOfWeek.Sunday, DayOfWeek.Saturday, DayOfWeek.Monday })
        {
            settings.SetWeekStart(day);
            Assert.Equal(day, settings.GetWeekStart());
        }
    }

    [Fact]
    public void Tout_est_anime_sauf_choix_contraire()
    {
        using var folder = new TempFolder();
        using var db = Database.Open(folder.File("redtime.db"));
        var settings = new SettingsStore(db);

        Assert.Equal(AnimationLevel.All, settings.GetAnimations());
        foreach (var level in new[] { AnimationLevel.Opening, AnimationLevel.None, AnimationLevel.All })
        {
            settings.SetAnimations(level);
            Assert.Equal(level, settings.GetAnimations());
        }
    }
}
