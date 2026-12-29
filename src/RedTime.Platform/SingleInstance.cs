namespace RedTime.Platform;

/// <summary>Garantit un seul agent et une seule fenêtre par dossier de données.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;

    private SingleInstance(Mutex mutex) => _mutex = mutex;

    /// <returns><c>null</c> si une autre instance tourne déjà.</returns>
    public static SingleInstance? TryAcquire(InstanceRole role, string instanceId)
    {
        // Seule l'existence du mutex compte : Windows le détruit avec le processus, même après un plantage.
        var mutex = new Mutex(initiallyOwned: false, MutexName(role, instanceId), out var created);
        if (created)
        {
            return new SingleInstance(mutex);
        }

        mutex.Dispose();
        return null;
    }

    /// <summary>
    /// Attend que ce programme ait tout enregistré et se termine. Sa fenêtre disparaît avant : elle ne suffit pas
    /// pour le savoir.
    /// </summary>
    public static bool WaitForExit(InstanceRole role, string instanceId, TimeSpan timeout)
    {
        var deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        while (Mutex.TryOpenExisting(MutexName(role, instanceId), out var mutex))
        {
            mutex.Dispose();
            if (Environment.TickCount64 >= deadline)
            {
                return false;
            }

            Thread.Sleep(50);
        }

        return true;
    }

    private static string MutexName(InstanceRole role, string instanceId) =>
        $@"Local\{InstanceSignal.WindowName(role, instanceId)}";

    public void Dispose() => _mutex.Dispose();
}
