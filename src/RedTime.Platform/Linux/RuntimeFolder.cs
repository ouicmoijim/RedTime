namespace RedTime.Platform;

/// <summary>
/// Dossier de la session, vidé à sa fermeture et lisible par l'utilisateur seulement. RedTime y met ses connexions
/// et le script donné à KWin.
/// </summary>
public static class RuntimeFolder
{
    public static string Path { get; } = Create();

    private static string Create()
    {
        var session = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        var path = string.IsNullOrEmpty(session)
            ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"redtime-{Environment.UserName}")
            : System.IO.Path.Combine(session, "redtime");
        DataFolder.CreatePrivate(path);
        return path;
    }
}
