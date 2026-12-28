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
        var mutex = new Mutex(initiallyOwned: false, $@"Local\{InstanceSignal.WindowName(role, instanceId)}", out var created);
        if (created)
        {
            return new SingleInstance(mutex);
        }

        mutex.Dispose();
        return null;
    }

    public void Dispose() => _mutex.Dispose();
}
