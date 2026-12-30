using System.Runtime.InteropServices;

namespace RedTime.Agent;

/// <summary>Passe après tout le reste, surtout après un jeu.</summary>
internal static partial class EfficiencyMode
{
    private const int TimerSlack = 29;

    // Tolérance donnée à Linux pour regrouper nos réveils avec d'autres.
    private const uint SlackNanoseconds = 200_000_000;

    public static void Enable()
    {
        // Un échec n'empêche rien.
        _ = SetPriority(0, 0, 10);
        _ = Control(TimerSlack, SlackNanoseconds, 0, 0, 0);
    }

    [LibraryImport("libc", EntryPoint = "setpriority")]
    private static partial int SetPriority(int which, uint who, int priority);

    [LibraryImport("libc", EntryPoint = "prctl")]
    private static partial int Control(int option, nuint a, nuint b, nuint c, nuint d);
}
