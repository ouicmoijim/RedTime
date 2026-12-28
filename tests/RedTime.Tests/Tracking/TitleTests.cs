using RedTime.Core.Apps;

namespace RedTime.Tests.Tracking;

public class TitleTests
{
    [Theory]
    [InlineData("lichii.exe", "Fritchii | v5.7 | Clang 22.1.8 | Castlevania: Aria of Sorrow (64-bit) | Nvidia", "Castlevania: Aria of Sorrow")]
    [InlineData("lichii.exe", "Fritchii | v6.0.1-rc2 | MSVC 19.4 | Castlevania: Aria of Sorrow (64-bit) | AMD", "Castlevania: Aria of Sorrow")]
    [InlineData("lichii.exe", "Fritchii | v5.7 | Clang 22.1.8 | Banjo™ + Kazooie® - Édition (Gold) (32-bit) | Intel", "Banjo + Kazooie - Édition (Gold)")]
    [InlineData("lichii.exe", "Fritchii | v5.7 | Clang 22.1.8", null)]
    [InlineData("lichii.exe", "Fritchii", null)]
    [InlineData("yuzu.exe", "yuzu 1734 | Pikmin (64-bit) | 1.0.0 | NVIDIA", "Pikmin")]
    [InlineData("yuzu_ea.exe", "yuzu Early Access 4176 | Pikmin (64-bit) | NVIDIA", "Pikmin")]
    [InlineData("yuzu.exe", "yuzu 1230| Pikmin - Edition: 2 | 1.0.0 | HEAD-5a2c1f", "Pikmin - Edition: 2")]
    [InlineData("yuzu_ea.exe", "yuzu 1230 | Pikmin             .", "Pikmin")]
    [InlineData("yuzu.exe", "yuzu | main-5a2c1f", null)]
    [InlineData("yuzu.exe", "yuzu 1230| HEAD-5a2c1f", null)]
    [InlineData("yuzu.exe", "yuzu Early Access 4176", null)]
    [InlineData("yuzu.exe", "Configurer yuzu", null)]
    [InlineData("Ryujinx.exe", "Ryujinx 1.1.1215 - Fire Emblem Engage v1.0.0 (010015100B514000) (64-bit)", "Fire Emblem Engage")]
    [InlineData("Ryujinx.exe", "Ryujinx 1.1.1215 - Jeu - Suite (010015100B514000) (64-bit)", "Jeu - Suite")]
    [InlineData("Ryujinx.exe", "Ryujinx 1.1.1215", null)]
    [InlineData("Ryujinx.exe", "Ryujinx - Settings", null)]
    public void Les_emulateurs_connus_donnent_le_nom_du_jeu(string exe, string title, string? game)
    {
        var preset = Presets.Apps.Single(p => p.Matchers.Contains(new AppMatcher(MatcherType.Exe, exe)));
        var parser = new TitleParser(Emulator(preset.Name), preset.TitlePatterns);

        Assert.Equal(game, parser.FindGame(title));
    }

    [Theory]
    [InlineData("Dolphin 2412 | JIT64 DC | Vulkan | HLE | [Luigi] (GLMP01)", "Dolphin 2503a | JIT64 SC | OpenGL | LLE | Metroid: Prime 2 (G2ME01)", "Metroid: Prime 2", "Dolphin 2503a")]
    [InlineData("FPS: 59.94 | Vulkan | 0.0.34 | [Demon] [BLUS30443]", "FPS: 30.10 | Vulkan | 0.0.35-1 | Persona 5 [NPUB31848]", "Persona 5", "RPCS3 0.0.35")]
    [InlineData("[Okami] | PCSX2 v2.0.2", "Okami 2 | PCSX2 v2.2.0", "Okami 2", "PCSX2 v2.2.0")]
    [InlineData("Playing [Pokémon] - Émulateur 1.2", "Playing Tetris DX - Émulateur 1.3", "Tetris DX", "Émulateur 1.3")]
    [InlineData("[Chrono Trigger]", "Super Metroid", "Super Metroid", null)]
    public void Montrer_le_jeu_dans_un_titre_suffit_pour_reconnaitre_les_autres(
        string example, string other, string game, string? menu)
    {
        var start = example.IndexOf('[', StringComparison.Ordinal);
        var end = example.IndexOf(']', StringComparison.Ordinal);
        var title = example.Remove(end, 1).Remove(start, 1);

        var pattern = TitleRule.Build(title, start, end - start - 1);

        Assert.NotNull(pattern);
        var parser = new TitleParser(Emulator("Mon émulateur"), [pattern]);
        Assert.Equal(game, parser.FindGame(other));
        if (menu is not null)
        {
            Assert.Null(parser.FindGame(menu));
        }
    }

    [Theory]
    [InlineData("Fritchii | v5.7 | Clang 22.1.8 | Castlevania: Aria of Sorrow (64-bit) | Nvidia", "lichii.exe", "Castlevania: Aria of Sorrow")]
    [InlineData("Émulateur 2 | Vulkan | Chrono - Trigger: DX | 60 FPS", "emu.exe", "Chrono - Trigger: DX")]
    [InlineData("mGBA - Golden Sun: Acte 2 - 0.10.3", "mGBA.exe", "Golden Sun: Acte 2")]
    [InlineData("Émulateur | Golden Sun 2 v1.0.3 [GMZE01] | 60", "emu.exe", "Golden Sun 2")]
    [InlineData("Émulateur : Golden Sun", "emu.exe", "Golden Sun")]
    [InlineData("Dolphin 2412 | JIT64 DC | Vulkan | HLE | Metroid Prime (GM8E01)", "Dolphin.exe", "Metroid Prime")]
    [InlineData("Chrono Trigger - Snes9x 1.62", "snes9x.exe", "Chrono Trigger")]
    [InlineData("1.2.3 | 60", "x.exe", "")]
    public void Un_nom_de_jeu_est_propose_d_avance(string title, string exe, string expected)
    {
        var (start, length) = TitleRule.Guess(title, exe);

        Assert.Equal(expected, title.Substring(start, length));
    }

    [Fact]
    public void Une_selection_vide_ne_donne_pas_de_regle() => Assert.Null(TitleRule.Build("Jeu  | 1", 3, 2));

    [Fact]
    public void Une_regle_invalide_est_ignoree_sans_bloquer_les_autres()
    {
        var parser = new TitleParser(Emulator("E"), ["(", "sans groupe", @"(?<game>a)\1", "^Jeu : (?<game>.+)$"]);

        Assert.Equal("Tetris", parser.FindGame("Jeu : Tetris"));
    }

    [Fact]
    public void Une_regle_trop_lente_est_abandonnee()
    {
        var parser = new TitleParser(Emulator("E"), ["^(?<game>(a+)+)$", "^(?<game>a+).$"]);

        Assert.Equal(new string('a', 40), parser.FindGame(new string('a', 40) + "!"));
        Assert.Equal(new string('a', 40), parser.FindGame(new string('a', 40)[..39] + "ab"));
    }

    [Fact]
    public void L_emulateur_qui_affiche_son_propre_nom_est_au_menu() =>
        Assert.Null(new TitleParser(Emulator("Snes9x"), ["^(?<game>.+)$"]).FindGame("Snes9x 1.62"));

    [Theory]
    [InlineData(@"C:\Jeux\Pikmin\yuzu.exe", "Pikmin")]
    [InlineData(@"C:\Jeux\Pikmin\emu\yuzu.exe", "Pikmin")]
    [InlineData(@"C:\Jeux\Pikmin\yuzu-windows-msvc\bin\yuzu.exe", "Pikmin")]
    [InlineData(null, null)]
    public void Le_dossier_donne_le_nom_du_jeu_seulement_si_l_option_est_active(string? path, string? game)
    {
        string[] titles = ["yuzu 1734"];

        Assert.Equal(new EmulatorContent(game), new TitleParser(Emulator("yuzu") with { UsesFolderName = true }, []).Read(titles, path));
        Assert.Equal(new EmulatorContent(null), new TitleParser(Emulator("yuzu"), []).Read(titles, path));
        Assert.Null(new TitleParser(Emulator("yuzu") with { UsesFolderName = true }, []).Read([], path));
    }

    private static TrackedApp Emulator(string name) => new(1, AppKind.Emulator, name, AppStatus.Tracked, null);
}
