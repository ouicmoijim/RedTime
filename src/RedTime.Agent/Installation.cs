using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using Microsoft.Data.Sqlite;
using RedTime.Core;
using RedTime.Platform;
using RedTime.Platform.Storage;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RedTime.Agent;

/// <summary>
/// Appels de l'installateur (Velopack). Il lance RedTime.exe à chaque étape avec un argument connu, et attend
/// qu'il se termine vite et sans rien afficher. L'agent s'en charge lui-même : charger la bibliothèque de
/// Velopack ici alourdirait un programme qui reste ouvert pendant les jeux.
/// </summary>
internal static class Installation
{
    private const string HookPrefix = "--veloapp-";
    private const string UninstallHook = HookPrefix + "uninstall";

    // Après une désinstallation : demander ce que deviennent les données.
    private const string FarewellFlag = "--farewell";

    /// <returns>Vrai si RedTime a été lancé pour une étape de l'installation, et n'a donc pas à démarrer.</returns>
    public static bool Handle(string[] args)
    {
        switch (args)
        {
            case [UninstallHook, ..]:
                OnUninstall();
                return true;

            // Installation et mise à jour : rien à préparer. La base s'adapte à sa première ouverture.
            case [var hook, ..] when hook.StartsWith(HookPrefix, StringComparison.Ordinal):
                return true;

            case [FarewellFlag, var language, .. var rest]:
                Language.IsFrench = language == "fr";
                AskAboutData(DataFolder.Open(LaunchOptions.Parse(rest).DataDir));
                return true;

            default:
                return false;
        }
    }

    private static void OnUninstall()
    {
        var program = Environment.ProcessPath!;
        try
        {
            new StartupEntry(program).Forget();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            // Windows ignore une entrée dont le programme a disparu.
        }

        var folder = DataFolder.Open(null);
        if (!File.Exists(folder.DatabasePath))
        {
            return;
        }

        // L'installateur supprime ce programme dès qu'il se termine, et n'attend pas une réponse. La question est
        // donc posée par une copie, placée dans le dossier temporaire que Windows nettoie de lui-même.
        try
        {
            var copy = Path.Combine(Directory.CreateTempSubdirectory("RedTime-").FullName, "RedTime.exe");
            File.Copy(program, copy);
            var start = new ProcessStartInfo(copy) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() };
            start.ArgumentList.Add(FarewellFlag);
            start.ArgumentList.Add(ReadLanguage(folder));
            Process.Start(start)?.Dispose();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception)
        {
            // Sans question, les données restent : c'est le choix sans danger.
        }
    }

    private static string ReadLanguage(DataFolder folder)
    {
        Language.IsFrench = WindowsLanguage.IsFrench;
        try
        {
            // En lecture seule : ce n'est pas le moment d'adapter la base ni d'en faire une copie.
            using var connection = Database.OpenReadOnly(folder.DatabasePath);
            new SettingsStore(connection).ApplyLanguage();
        }
        catch (SqliteException)
        {
        }

        return Language.IsFrench ? "fr" : "en";
    }

    private static void AskAboutData(DataFolder folder)
    {
        // Une autre copie de RedTime se sert encore de ces données.
        if (InstanceSignal.IsRunning(InstanceRole.Agent, folder.InstanceId) || !File.Exists(folder.DatabasePath))
        {
            return;
        }

        if (!WantsToErase(folder))
        {
            return;
        }

        try
        {
            folder.Erase();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            PInvoke.MessageBox(
                HWND.Null, $"{Strings.EraseFailed}\n\n{folder.Path}", Strings.AppName, MESSAGEBOX_STYLE.MB_ICONERROR);
        }
    }

    private static unsafe bool WantsToErase(DataFolder folder)
    {
        const int Keep = 100;
        const int Erase = 101;

        fixed (char* title = Strings.AppName)
        fixed (char* question = Strings.FarewellTitle)
        fixed (char* text = $"{Strings.FarewellText}\n\n{folder.Path}")
        fixed (char* keep = Strings.FarewellKeep)
        fixed (char* erase = Strings.FarewellErase)
        {
            var buttons = stackalloc TASKDIALOG_BUTTON[]
            {
                new() { nButtonID = Keep, pszButtonText = keep },
                new() { nButtonID = Erase, pszButtonText = erase },
            };
            var config = new TASKDIALOGCONFIG
            {
                cbSize = (uint)sizeof(TASKDIALOGCONFIG),
                hInstance = PInvoke.GetModuleHandle((PCWSTR)null),

                // Échap et la croix sont permis : fermer la question garde les données.
                dwFlags = TASKDIALOG_FLAGS.TDF_USE_COMMAND_LINKS | TASKDIALOG_FLAGS.TDF_ALLOW_DIALOG_CANCELLATION
                    | TASKDIALOG_FLAGS.TDF_SIZE_TO_CONTENT,
                pszWindowTitle = title,
                pszMainInstruction = question,
                pszContent = text,
                cButtons = 2,
                pButtons = buttons,
                nDefaultButton = Keep,
            };
            int choice;
            return PInvoke.TaskDialogIndirect(&config, &choice, null, null).Succeeded && choice == Erase;
        }
    }
}
