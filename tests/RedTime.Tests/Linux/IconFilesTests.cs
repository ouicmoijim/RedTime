using RedTime.Platform.Observation;

namespace RedTime.Tests.Linux;

public sealed class IconFilesTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly IconFiles _icons;

    public IconFilesTests()
    {
        Write("applications/org.example.Paint.desktop", "[Desktop Entry]\nType=Application\nName=Paint\nExec=flatpak run org.example.Paint\nIcon=org.example.Paint\n");
        Write("applications/notes.desktop", "[Desktop Entry]\nType=Application\nName=Notes\nExec=/usr/bin/notes %U\nIcon=notes\n");
        Write("icons/hicolor/32x32/apps/notes.png", "petite");
        Write("icons/hicolor/128x128/apps/notes.png", "grande");
        Write("pixmaps/org.example.Paint.png", "paint");
        _icons = new IconFiles(new DesktopEntries([_temp.File("applications")]), [_temp.File("")]);
    }

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Un_programme_a_l_icone_la_plus_nette_de_son_lanceur() =>
        Assert.Equal("grande", File.ReadAllText(_icons.Find("/usr/bin/notes")!));

    [Fact]
    public void Une_app_Flatpak_se_retrouve_par_son_paquet()
    {
        Assert.Null(_icons.Find("/app/bin/paint-bin"));
        Assert.Equal("paint", File.ReadAllText(_icons.Find("/app/bin/paint-bin", "org.example.Paint")!));
    }

    [Fact]
    public void Un_lanceur_ne_fait_jamais_lire_un_fichier_ailleurs()
    {
        Write("secret.png", "non");
        Assert.Null(_icons.FindNamed("../../../../../secret"));
        Assert.Null(_icons.FindNamed(_temp.File("applications/notes.desktop")));
    }

    private void Write(string path, string text)
    {
        var file = _temp.File(path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
