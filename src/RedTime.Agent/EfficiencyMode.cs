using Windows.Win32;
using Windows.Win32.System.Threading;

namespace RedTime.Agent;

/// <summary>
/// Demande à Windows de traiter l'agent comme une tâche de fond (EcoQoS) : cœurs économes et
/// fréquence basse, pour laisser le processeur au jeu.
/// </summary>
internal static class EfficiencyMode
{
    public static unsafe void Enable()
    {
        var state = new PROCESS_POWER_THROTTLING_STATE
        {
            Version = PInvoke.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
            ControlMask = PInvoke.PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
            StateMask = PInvoke.PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
        };

        // Sans effet sur un Windows trop ancien; l'agent fonctionne quand même.
        PInvoke.SetProcessInformation(
            PInvoke.GetCurrentProcess(),
            PROCESS_INFORMATION_CLASS.ProcessPowerThrottling,
            &state,
            (uint)sizeof(PROCESS_POWER_THROTTLING_STATE));
    }
}
