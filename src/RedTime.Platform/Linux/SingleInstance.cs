namespace RedTime.Platform;

/// <summary>Garantit un seul agent et une seule fenêtre par dossier de données.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly FileStream _lock;

    private SingleInstance(FileStream file) => _lock = file;

    /// <returns><c>null</c> si une autre instance tourne déjà.</returns>
    public static SingleInstance? TryAcquire(InstanceRole role, string instanceId)
    {
        try
        {
            // Seul le verrou compte : Linux le retire avec le processus, même après un plantage. Le fichier reste.
            return new SingleInstance(new FileStream(PathOf(role, instanceId), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Attend que ce programme ait tout enregistré et se termine.</summary>
    public static bool WaitForExit(InstanceRole role, string instanceId, TimeSpan timeout)
    {
        var deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        while (true)
        {
            using (var free = TryAcquire(role, instanceId))
            {
                if (free is not null)
                {
                    return true;
                }
            }

            if (Environment.TickCount64 >= deadline)
            {
                return false;
            }

            Thread.Sleep(50);
        }
    }

    public void Dispose() => _lock.Dispose();

    private static string PathOf(InstanceRole role, string instanceId) =>
        Path.Combine(RuntimeFolder.Path, $"{InstanceSignal.NameOf(role, instanceId)}.lock");
}
