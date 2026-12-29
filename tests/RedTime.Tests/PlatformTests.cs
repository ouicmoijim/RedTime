using RedTime.Platform;
using RedTime.Platform.Storage;

namespace RedTime.Tests;

public class PlatformTests
{
    [Fact]
    public void Le_dossier_de_donnees_est_cree()
    {
        using var temp = new TempFolder();
        var path = temp.File(@"un\deux");

        Assert.Equal(path, DataFolder.Open(path).Path);
        Assert.True(Directory.Exists(path));
    }

    [Fact]
    public void Tout_supprimer_ne_touche_pas_aux_fichiers_des_autres()
    {
        using var temp = new TempFolder();
        var folder = DataFolder.Open(temp.File("donnees"));
        Fill(folder);
        folder.Erase();
        Assert.False(Directory.Exists(folder.Path));

        // Le dossier contient aussi autre chose : il reste, avec ce qui n'est pas à RedTime.
        folder = DataFolder.Open(folder.Path);
        Fill(folder);
        var photo = Path.Combine(folder.Path, "photo.jpg");
        File.WriteAllText(photo, "à moi");
        folder.Erase();
        Assert.Equal([photo], Directory.EnumerateFileSystemEntries(folder.Path));

        static void Fill(DataFolder folder)
        {
            using (var db = Database.Open(folder.DatabasePath))
            {
                Assert.True(Backups.MakeDaily(db, folder.DatabasePath, new DateOnly(2026, 12, 29)));
            }

            new ErrorLog(folder.LogDirectory, "test").Write("Contexte");
            Directory.CreateDirectory(folder.IconDirectory);
            File.WriteAllText(Path.Combine(folder.IconDirectory, "1.png"), string.Empty);
        }
    }

    [Fact]
    public void Une_base_ouverte_ailleurs_n_est_pas_supprimee_a_moitie()
    {
        using var temp = new TempFolder();
        var folder = DataFolder.Open(temp.Path);
        using var db = Database.Open(folder.DatabasePath);
        Backups.MakeDaily(db, folder.DatabasePath, new DateOnly(2026, 12, 29));

        Assert.ThrowsAny<IOException>(folder.Erase);
        Assert.True(File.Exists(folder.DatabasePath));
        Assert.Single(Backups.List(folder.DatabasePath));
    }

    [Fact]
    public void Le_meme_dossier_ecrit_autrement_donne_la_meme_instance()
    {
        using var temp = new TempFolder();
        var id = DataFolder.Open(temp.Path).InstanceId;

        Assert.Equal(id, DataFolder.Open(temp.Path + @"\").InstanceId);
        Assert.Equal(id, DataFolder.Open(temp.Path.ToUpperInvariant()).InstanceId);
        Assert.NotEqual(id, DataFolder.Open(temp.File("autre")).InstanceId);
    }

    [Fact]
    public void Une_seule_instance_par_role_et_par_dossier()
    {
        var id = Guid.NewGuid().ToString("N");
        using (var first = SingleInstance.TryAcquire(InstanceRole.Agent, id))
        {
            Assert.NotNull(first);
            Assert.Null(SingleInstance.TryAcquire(InstanceRole.Agent, id));

            using var ui = SingleInstance.TryAcquire(InstanceRole.Ui, id);
            Assert.NotNull(ui);
        }

        using var next = SingleInstance.TryAcquire(InstanceRole.Agent, id);
        Assert.NotNull(next);
    }

    [Fact]
    public void Un_message_sans_destinataire_echoue_sans_bloquer()
    {
        var id = Guid.NewGuid().ToString("N");

        Assert.False(InstanceSignal.IsRunning(InstanceRole.Agent, id));
        Assert.False(InstanceSignal.Send(InstanceRole.Agent, id, InstanceCommand.Show));
    }

    [Theory]
    [InlineData(InstanceCommand.Show)]
    [InlineData(InstanceCommand.UiClosed)]
    [InlineData(InstanceCommand.Quit)]
    [InlineData(InstanceCommand.DataChanged)]
    [InlineData(InstanceCommand.ConfigChanged)]
    public void Chaque_commande_survit_a_l_aller_retour(InstanceCommand command)
    {
        Assert.True(InstanceSignal.TryParse(InstanceSignal.ToMessage(command), out var parsed));
        Assert.Equal(command, parsed);
    }

    [Fact]
    public void Un_message_de_Windows_n_est_pas_une_commande()
    {
        Assert.False(InstanceSignal.TryParse(0x0010, out _));
        Assert.False(InstanceSignal.TryParse(0x8000 + 100, out _));
    }

    [Fact]
    public void Le_journal_garde_l_erreur_complete()
    {
        using var temp = new TempFolder();
        var log = new ErrorLog(temp.File("logs"), "test");

        log.Write("Contexte", new InvalidOperationException("cause"));

        var text = File.ReadAllText(log.FilePath);
        Assert.Contains("Contexte", text, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException: cause", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_journal_ne_grossit_pas_sans_limite()
    {
        using var temp = new TempFolder();
        var log = new ErrorLog(temp.Path, "test", maxBytes: 1000);

        for (var i = 0; i < 200; i++)
        {
            log.Write(new string('x', 100));
        }

        var files = new DirectoryInfo(temp.Path).GetFiles();
        Assert.Equal(3, files.Length);
        Assert.All(files, f => Assert.InRange(f.Length, 1, 1200));
    }
}
