using RedTime.Platform.Observation;

namespace RedTime.Agent.Windows;

/// <summary>Bureau qui annonce ses fenêtres.</summary>
internal interface IWindowFeed
{
    /// <summary>Écoute jusqu'à ce que le bureau s'arrête, ou qu'on lui demande d'arrêter.</summary>
    Task ListenAsync(CancellationToken stop);

    /// <summary>L'utilisateur a déclaré un émulateur : il faut peut-être le titre d'une fenêtre déjà annoncée.</summary>
    void AskAgain()
    {
    }
}

/// <summary>
/// Reçoit les fenêtres annoncées, sur n'importe quel fil, et les transmet à celui de l'agent. Ne garde le titre que des
/// émulateurs.
/// </summary>
/// <param name="isEmulator">À appeler sur le fil de l'agent.</param>
internal sealed class WindowSink(AgentLoop loop, WindowList windows, Func<DesktopWindow, bool> isEmulator)
{
    public void Clear() => loop.Post(windows.Clear);

    public void Remove(string id) => loop.Post(() => windows.Remove(id));

    public void Activate(string? id) => loop.Post(() => windows.Activate(id));

    public void SetTitle(string id, string title) => loop.Post(() => windows.SetTitle(id, title));

    /// <param name="wantsTitle">Reçoit, sur le fil de l'agent, s'il faut aussi donner son titre.</param>
    public void Add(DesktopWindow window, Action<bool> wantsTitle) => loop.Post(() =>
    {
        windows.Add(window);
        wantsTitle(isEmulator(window));
    });

    /// <summary>Le bureau donne tout d'un coup, titres compris.</summary>
    /// <returns>Les fenêtres dont un changement de titre compte.</returns>
    public Task<HashSet<string>> ReplaceAsync(IReadOnlyCollection<(DesktopWindow Window, string Title)> all, string? active)
    {
        var done = new TaskCompletionSource<HashSet<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        loop.Post(() =>
        {
            windows.Replace([.. all.Select(w => w.Window)], active);
            var titled = new HashSet<string>();
            foreach (var (window, title) in all)
            {
                if (isEmulator(window))
                {
                    titled.Add(window.Id);
                    windows.SetTitle(window.Id, title);
                }
            }

            done.SetResult(titled);
        });
        return done.Task;
    }
}
