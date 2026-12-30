namespace RedTime.Agent;

internal enum DesktopKind
{
    /// <summary>Bureau que RedTime ne sait pas encore écouter.</summary>
    Unknown,
    Plasma,
    Gnome,
    Hyprland,
    Sway,
    Niri,
}

/// <param name="Address">Connexion du bureau, pour ceux qui en ont une.</param>
internal readonly record struct DesktopEnvironment(DesktopKind Kind, string? Address = null)
{
    public static DesktopEnvironment Detect(Func<string, string?> variable)
    {
        string? Read(string name) => variable(name) is { Length: > 0 } value ? value : null;

        // Les bureaux à connexion d'abord : ils disent avec certitude lequel tourne.
        if (Read("NIRI_SOCKET") is { } niri)
        {
            return new(DesktopKind.Niri, niri);
        }

        if (Read("HYPRLAND_INSTANCE_SIGNATURE") is { } hyprland && Read("XDG_RUNTIME_DIR") is { } runtime)
        {
            return new(DesktopKind.Hyprland, Path.Combine(runtime, "hypr", hyprland));
        }

        if (Read("SWAYSOCK") is { } sway)
        {
            return new(DesktopKind.Sway, sway);
        }

        // Une liste, du plus précis au plus général : « ubuntu:GNOME ».
        foreach (var name in (Read("XDG_CURRENT_DESKTOP") ?? string.Empty).Split(':'))
        {
            switch (name.ToUpperInvariant())
            {
                case "KDE":
                    return new(DesktopKind.Plasma);
                case "GNOME":
                    return new(DesktopKind.Gnome);
            }
        }

        return default;
    }

    /// <summary>Connexion de Wayland, ou <c>null</c> sous X11.</summary>
    public static string? WaylandSocket(Func<string, string?> variable) => variable("WAYLAND_DISPLAY") switch
    {
        null or "" => null,
        ['/', ..] path => path,
        var name => variable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime ? Path.Combine(runtime, name) : null,
    };
}
