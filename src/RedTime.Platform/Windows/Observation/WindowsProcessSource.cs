using System.Diagnostics;
using RedTime.Core.Tracking;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Diagnostics.ToolHelp;
using Windows.Win32.System.Threading;

namespace RedTime.Platform.Observation;

/// <summary>
/// Liste des processus de Windows. Demande seulement <c>PROCESS_QUERY_LIMITED_INFORMATION</c>, qui ne
/// permet ni de lire la mémoire d'un programme ni de le modifier.
/// </summary>
public sealed unsafe class WindowsProcessSource : IProcessSource
{
    private const nint InvalidHandle = -1;

    public void List(ProcessVisitor visitor)
    {
        var snapshot = PInvoke.CreateToolhelp32Snapshot(CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPPROCESS, 0);
        if ((nint)snapshot.Value == InvalidHandle)
        {
            // Une liste vide ferait croire que toutes les apps se sont fermées.
            throw new System.ComponentModel.Win32Exception();
        }

        try
        {
            var entry = new PROCESSENTRY32W { dwSize = (uint)sizeof(PROCESSENTRY32W) };
            for (var found = PInvoke.Process32FirstW(snapshot, &entry); found; found = PInvoke.Process32NextW(snapshot, &entry))
            {
                visitor(entry.th32ProcessID, entry.th32ParentProcessID, entry.szExeFile.AsReadOnlySpan().SliceAtNull());
            }
        }
        finally
        {
            PInvoke.CloseHandle(snapshot);
        }
    }

    public IProcessHandle? Open(uint processId)
    {
        var handle = PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        return handle.IsNull ? null : new WindowsProcess(handle);
    }

    public IReadOnlyList<string> Titles(uint processId) => OpenWindows.TitlesOf(processId);

    public void ListWindows(HashSet<uint> processIds) => OpenWindows.AddOwners(processIds);

    private sealed class WindowsProcess(HANDLE handle) : IProcessHandle
    {
        private const uint StillActive = 259;

        private HANDLE _handle = handle;

        public string? Path
        {
            get
            {
                Span<char> buffer = stackalloc char[1024];
                var length = (uint)buffer.Length;
                fixed (char* text = buffer)
                {
                    return PInvoke.QueryFullProcessImageName(_handle, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, text, &length)
                        ? new string(text, 0, (int)length)
                        : null;
                }
            }
        }

        public string? PackageFamilyName
        {
            get
            {
                Span<char> buffer = stackalloc char[128];
                var length = (uint)buffer.Length;
                fixed (char* text = buffer)
                {
                    // La plupart des programmes n'ont pas de paquet : la longueur compte le zéro final.
                    return PInvoke.GetPackageFamilyName(_handle, &length, text) == WIN32_ERROR.ERROR_SUCCESS && length > 1
                        ? new string(text, 0, (int)length - 1)
                        : null;
                }
            }
        }

        public string? Description
        {
            get
            {
                try
                {
                    return Path is { } path ? FileVersionInfo.GetVersionInfo(path).FileDescription : null;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    return null;
                }
            }
        }

        public bool LooksLikeGame => Path is { } path && GameFolder.LooksLikeGame(path);

        public DateTimeOffset? StartedUtc => ReadTimes(out var started, out _) ? started : null;

        public DateTimeOffset? ExitedUtc
        {
            get
            {
                uint code;
                return PInvoke.GetExitCodeProcess(_handle, &code) && code != StillActive && ReadTimes(out _, out var exited)
                    ? exited
                    : null;
            }
        }

        public void Dispose()
        {
            if (!_handle.IsNull)
            {
                PInvoke.CloseHandle(_handle);
                _handle = default;
            }
        }

        private bool ReadTimes(out DateTimeOffset started, out DateTimeOffset exited)
        {
            System.Runtime.InteropServices.ComTypes.FILETIME creation, exit, kernel, user;
            if (!PInvoke.GetProcessTimes(_handle, &creation, &exit, &kernel, &user))
            {
                started = exited = default;
                return false;
            }

            started = ToUtc(creation);
            exited = ToUtc(exit);
            return true;
        }

        private static DateTimeOffset ToUtc(System.Runtime.InteropServices.ComTypes.FILETIME time) =>
            new(DateTime.FromFileTimeUtc(((long)time.dwHighDateTime << 32) | (uint)time.dwLowDateTime));
    }
}
