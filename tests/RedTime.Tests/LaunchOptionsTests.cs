using RedTime.Core;

namespace RedTime.Tests;

public class LaunchOptionsTests
{
    [Fact]
    public void Sans_argument_la_fenetre_s_ouvre_avec_le_dossier_par_defaut() =>
        Assert.Equal(new LaunchOptions(null, false), LaunchOptions.Parse([]));

    [Fact]
    public void Lit_le_dossier_et_le_mode_arriere_plan_dans_n_importe_quel_ordre()
    {
        var expected = new LaunchOptions(@"D:\Mes données", true);

        Assert.Equal(expected, LaunchOptions.Parse(["--background", "--data-dir", @"D:\Mes données"]));
        Assert.Equal(expected, LaunchOptions.Parse(["--data-dir", @"D:\Mes données", "--background"]));
    }

    [Fact]
    public void Ignore_un_argument_inconnu() =>
        Assert.True(LaunchOptions.Parse(["--inconnu", "--background"]).Background);

    [Theory]
    [InlineData("--data-dir")]
    [InlineData("--data-dir", " ")]
    public void Refuse_un_dossier_manquant(params string[] args) =>
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(args));
}
