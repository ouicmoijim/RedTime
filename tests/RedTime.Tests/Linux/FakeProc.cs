using System.Runtime.CompilerServices;
using RedTime.Core.Apps;
using RedTime.Platform.Observation;

namespace RedTime.Tests.Linux;

internal static class Setup
{
    /// <summary>Ces tests tournent aussi sur Windows : les noms Linux doivent y être reconnus.</summary>
    [ModuleInitializer]
    public static void KnowLinux() => Presets.KnowsLinux = true;
}

/// <summary>Faux <c>/proc</c>. Les heures sont en secondes depuis le démarrage de l'ordinateur.</summary>
internal sealed class FakeProc : IProcFiles
{
    private readonly Dictionary<int, Process> _processes = [];

    public TimeSpan SinceBoot { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Processus dont la ligne de commande a été lue.</summary>
    public HashSet<int> CommandLinesRead { get; } = [];

    public int StatReads { get; private set; }

    /// <param name="program"><c>null</c> pour un processus du système.</param>
    public void Start(int id, string? program, int parent = 1, double at = 60, string? cgroup = null, string? folder = null, params string[] command) =>
        _processes[id] = new Process(program, parent, at, cgroup, folder, command);

    public void Exec(int id, string program) => _processes[id] = _processes[id] with { Program = program };

    public void Zombie(int id) => _processes[id] = _processes[id] with { State = 'Z' };

    public void Kill(int id) => _processes.Remove(id);

    public IEnumerable<int> Ids() => [.. _processes.Keys];

    public string? Program(int processId) => _processes.GetValueOrDefault(processId)?.Program;

    public string? WorkingFolder(int processId) => _processes.GetValueOrDefault(processId)?.Folder;

    public string? Cgroup(int processId) => _processes.GetValueOrDefault(processId)?.Cgroup;

    public string? Stat(int processId)
    {
        StatReads++;

        // Le nom contient exprès une espace et des parenthèses, comme « tmux: server (1) ».
        return _processes.GetValueOrDefault(processId) is { } p
            ? $"{processId} (un (nom) x) {p.State} {p.Parent} 1 1 0 -1 4194304 0 0 0 0 0 0 0 0 20 0 1 0 {(long)(p.At * 100)} 0 0 1844674407"
            : null;
    }

    public string[] CommandLine(int processId)
    {
        CommandLinesRead.Add(processId);
        return _processes.GetValueOrDefault(processId)?.Command ?? [];
    }

    private sealed record Process(string? Program, int Parent, double At, string? Cgroup, string? Folder, string[] Command)
    {
        public char State { get; init; } = 'S';
    }
}
