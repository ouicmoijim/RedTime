using RedTime.Core.Apps;
using RedTime.Platform.Steam;

namespace RedTime.Tests;

public class SteamLibraryTests
{
    [Fact]
    public void Un_jeu_Steam_est_retrouve_a_partir_de_son_executable()
    {
        using var temp = new TempFolder();
        Directory.CreateDirectory(temp.File("steamapps/common/Mon Jeu/bin"));
        File.WriteAllText(temp.File("steamapps/appmanifest_1.acf"), "\"AppState\" { \"appid\" \"1\" \"name\" \"Autre\" \"installdir\" \"Mon Jeu 2\" }");
        File.WriteAllText(temp.File("steamapps/appmanifest_2.acf"), "\"AppState\" { \"appid\" \"2\" \"name\" \"Automata™\" \"installdir\" \"Mon Jeu\" }");
        var steam = new SteamLibrary();

        Assert.Equal(new SteamGame(2, "Automata™"), steam.FindByExecutable(temp.File("steamapps/Common/mon jeu/bin/jeu.exe")));
        Assert.Null(steam.FindByExecutable(temp.File("steamapps/common/Inconnu/jeu.exe")));
        Assert.Null(steam.FindByExecutable(temp.File("steamapps/common/jeu.exe")));
        Assert.Null(steam.FindByExecutable(@"C:\Windows\explorer.exe"));
    }

    [Fact]
    public void Sous_Windows_les_dossiers_sont_separes_autrement()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Propre à Windows.");
        using var temp = new TempFolder();
        Directory.CreateDirectory(temp.File("steamapps"));
        File.WriteAllText(temp.File("steamapps/appmanifest_2.acf"), "\"AppState\" { \"appid\" \"2\" \"name\" \"Jeu\" \"installdir\" \"Mon Jeu\" }");

        Assert.Equal(new SteamGame(2, "Jeu"), new SteamLibrary().FindByExecutable($@"{temp.Path}\SteamApps\Common\mon jeu\bin\jeu.exe"));
    }
}
