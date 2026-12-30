using RedTime.Core.Tracking;

namespace RedTime.Platform.Observation;

/// <summary>Ce que le suivi demande au système : les processus, et ce que fait l'utilisateur.</summary>
public interface IDesktop
{
    IProcessSource Processes { get; }

    /// <param name="isLoading">L'app s'affiche, et le système ne dit pas encore laquelle.</param>
    /// <returns>Le processus de la fenêtre au premier plan, ou 0 s'il n'y en a pas ou si c'est le bureau.</returns>
    uint GetForegroundProcessId(out bool isLoading);

    /// <summary>Temps écoulé depuis le dernier geste au clavier ou à la souris. Les manettes ne comptent pas.</summary>
    TimeSpan GetIdleTime();

    /// <summary>Une app demande de garder l'écran allumé, comme un lecteur vidéo ou un appel.</summary>
    bool IsDisplayRequired();

    bool IsSessionLocked();

    ClockReading ReadClock();
}
