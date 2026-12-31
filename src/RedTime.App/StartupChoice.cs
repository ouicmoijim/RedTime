using System.IO;
using System.Security;
using RedTime.App.Pages;
using RedTime.Platform;

namespace RedTime.App;

/// <summary>Démarrer avec Windows : proposé à la première ouverture, puis dans les réglages.</summary>
public sealed class StartupChoice(AppServices services) : ObservableModel
{
    private readonly StartupEntry _entry = new(Program.AgentPath);

    /// <summary>
    /// Un essai lancé avec un autre dossier de données ne doit pas démarrer avec Windows à la place du vrai.
    /// </summary>
    public bool IsAvailable => services.Folder.IsDefault;

    public bool IsUnavailable => !IsAvailable;

    public bool IsEnabled
    {
        get => IsAvailable && _entry.IsEnabled;
        set => Change(value, opensWindow: false);
    }

    /// <summary>Montrer aussi la fenêtre. Sans effet si RedTime ne démarre pas avec Windows.</summary>
    public bool OpensWindow
    {
        get => IsAvailable && _entry.OpensWindow;
        set => Change(enabled: true, value);
    }

    /// <summary>L'utilisateur a pu le changer dans les paramètres de Windows.</summary>
    public void Refresh() => NotifyAll();

    private void Change(bool enabled, bool opensWindow)
    {
        try
        {
            _entry.Set(enabled, opensWindow);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            services.Corrections.Tell(Strings.StartupNotChanged);
        }

        NotifyAll();
    }
}
