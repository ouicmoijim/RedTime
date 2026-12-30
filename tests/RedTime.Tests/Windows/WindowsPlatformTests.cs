using Microsoft.Win32;
using RedTime.Platform;

namespace RedTime.Tests.Windows;

public class WindowsPlatformTests
{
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
}
