namespace RedTime.Core.Apps;

/// <summary>
/// Noms des apps connues sous Linux : leur programme, et leur identifiant pour le bureau (celui de Flatpak, du fichier
/// <c>.desktop</c> ou de la fenêtre). Chargé seulement sous Linux.
/// </summary>
internal static class LinuxApps
{
    private static readonly Dictionary<string, (AppTopic Topic, AppDefinition App)> s_names = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<string> s_patterns = [];

    // Apps de KnownApps qui existent aussi sous Linux. Même fiche sur les deux systèmes.
    private static readonly (string Name, string[] Names)[] s_shared =
    [
        // Émulateurs. « dolphin » tout court est le gestionnaire de dossiers de KDE.
        ("Fritchii", ["lichii"]),
        ("yuzu", ["yuzu", "yuzu-ea", "org.yuzu_emu.yuzu"]),
        ("Eden", ["eden", "dev.eden_emu.eden"]),
        ("Citron", ["citron", "org.citron_emu.citron"]),
        ("suyu", ["suyu", "dev.suyu_emu.suyu"]),
        ("Sudachi", ["sudachi"]),
        ("Ryujinx", ["Ryujinx", "Ryujinx.Ava", "org.ryujinx.Ryujinx", "io.github.ryubing.Ryujinx"]),
        ("Dolphin", ["dolphin-emu", "org.DolphinEmu.dolphin-emu"]),
        ("Cemu", ["Cemu", "info.cemu.Cemu"]),
        ("Azahar", ["azahar", "lime3ds", "lime3ds-gui", "org.azahar_emu.Azahar", "io.github.lime3ds.Lime3DS"]),
        ("Citra", ["citra-qt", "org.citra_emu.citra"]),
        ("mGBA", ["mgba-qt", "mgba", "io.mgba.mGBA"]),
        ("melonDS", ["melonDS", "net.kuribo64.melonDS"]),
        ("DeSmuME", ["desmume", "desmume-glade", "org.desmume.DeSmuME"]),
        ("VisualBoyAdvance-M", ["visualboyadvance-m", "com.vba_m.visualboyadvance-m"]),
        ("PCSX2", ["pcsx2-qt", "net.pcsx2.PCSX2"]),
        ("DuckStation", ["duckstation-qt", "org.duckstation.DuckStation"]),
        ("RPCS3", ["rpcs3", "net.rpcs3.RPCS3"]),
        ("PPSSPP", ["PPSSPPSDL", "PPSSPPQt", "ppsspp", "org.ppsspp.PPSSPP"]),
        ("shadPS4", ["shadps4", "net.shadps4.shadPS4"]),
        ("Vita3K", ["Vita3K"]),
        ("xemu", ["xemu", "app.xemu.xemu"]),
        ("Flycast", ["flycast", "org.flycast.Flycast"]),
        ("Snes9x", ["snes9x-gtk", "snes9x-qt", "snes9x", "com.snes9x.Snes9x"]),
        ("bsnes", ["bsnes", "dev.bsnes.bsnes"]),
        ("Mesen", ["Mesen"]),
        ("FCEUX", ["fceux"]),
        ("RMG", ["RMG", "com.github.Rosalie241.RMG"]),
        ("RetroArch", ["retroarch", "org.libretro.RetroArch"]),

        // Photo, dessin, 3D
        ("darktable", ["darktable", "org.darktable.Darktable"]),
        ("RawTherapee", ["rawtherapee", "com.rawtherapee.RawTherapee"]),
        ("Krita", ["krita", "org.kde.krita"]),
        ("GIMP", ["gimp*", "org.gimp.GIMP"]),
        ("Inkscape", ["inkscape", "org.inkscape.Inkscape"]),
        ("Aseprite", ["aseprite"]),
        ("Blender", ["blender", "org.blender.Blender"]),
        ("Maya", ["maya.bin"]),
        ("Houdini", ["houdini-bin", "houdinifx-bin", "houdinicore-bin"]),
        ("FreeCAD", ["FreeCAD", "org.freecad.FreeCAD", "org.freecadweb.FreeCAD"]),
        ("UltiMaker Cura", ["UltiMaker-Cura", "com.ultimaker.cura"]),
        ("PrusaSlicer", ["prusa-slicer", "com.prusa3d.PrusaSlicer"]),
        ("Bambu Studio", ["bambu-studio", "com.bambulab.BambuStudio"]),
        ("OrcaSlicer", ["orca-slicer", "io.github.softfever.OrcaSlicer"]),

        // Vidéo, musique
        ("DaVinci Resolve", ["resolve"]),
        ("Kdenlive", ["kdenlive", "org.kde.kdenlive"]),
        ("Shotcut", ["shotcut", "org.shotcut.Shotcut"]),
        ("OBS Studio", ["obs", "com.obsproject.Studio"]),
        ("REAPER", ["reaper", "fm.reaper.Reaper"]),
        ("Bitwig Studio", ["bitwig-studio", "com.bitwig.BitwigStudio"]),
        ("Audacity", ["audacity", "org.audacityteam.Audacity"]),
        ("MuseScore", ["mscore*", "musescore*", "org.musescore.MuseScore"]),

        // Bureau, sciences
        ("LibreOffice", ["org.libreoffice.LibreOffice"]),
        ("Obsidian", ["obsidian", "md.obsidian.Obsidian"]),
        ("Logseq", ["logseq", "com.logseq.Logseq"]),
        ("Anki", ["anki", "net.ankiweb.Anki"]),
        ("Zotero", ["zotero", "zotero-bin", "org.zotero.Zotero"]),
        ("MATLAB", ["MATLAB", "MATLABWindow"]),
        ("Mathematica", ["WolframNB", "Mathematica"]),
        ("GeoGebra", ["geogebra", "org.geogebra.GeoGebra"]),
        ("RStudio", ["rstudio"]),
        ("KiCad", ["kicad", "org.kicad.KiCad"]),

        // Programmation. Les éditeurs de JetBrains se nomment « jetbrains-… » dans leur fenêtre.
        ("Visual Studio Code", ["code", "code-oss", "com.visualstudio.code", "com.visualstudio.code-oss"]),
        ("IntelliJ IDEA", ["idea", "jetbrains-idea", "jetbrains-idea-ce", "com.jetbrains.IntelliJ-IDEA-Community", "com.jetbrains.IntelliJ-IDEA-Ultimate"]),
        ("PyCharm", ["pycharm", "jetbrains-pycharm", "jetbrains-pycharm-ce", "com.jetbrains.PyCharm-Community", "com.jetbrains.PyCharm-Professional"]),
        ("WebStorm", ["webstorm", "jetbrains-webstorm", "com.jetbrains.WebStorm"]),
        ("Rider", ["rider", "jetbrains-rider", "com.jetbrains.Rider"]),
        ("CLion", ["clion", "jetbrains-clion", "com.jetbrains.CLion"]),
        ("PhpStorm", ["phpstorm", "jetbrains-phpstorm", "com.jetbrains.PhpStorm"]),
        ("GoLand", ["goland", "jetbrains-goland", "com.jetbrains.GoLand"]),
        ("RustRover", ["rustrover", "jetbrains-rustrover", "com.jetbrains.RustRover"]),
        ("Android Studio", ["jetbrains-studio", "com.google.AndroidStudio"]),
        ("Eclipse", ["eclipse", "org.eclipse.Java"]),
        ("Sublime Text", ["sublime_text", "com.sublimetext.three"]),
        ("Zed", ["zed-editor", "zed", "dev.zed.Zed"]),
        ("Arduino IDE", ["arduino-ide", "cc.arduino.IDE2"]),
        ("Unity", ["Unity"]),
        ("Unreal Editor", ["UnrealEditor", "UE4Editor"]),
        ("Godot", ["godot*", "org.godotengine.Godot"]),
        ("LM Studio", ["lm-studio"]),
        ("Jan", ["jan", "ai.jan.Jan"]),
        ("Cursor", ["cursor"]),
        ("Windsurf", ["windsurf"]),

        // Quotidien
        ("Discord", ["Discord", "com.discordapp.Discord"]),
        ("Slack", ["slack", "com.slack.Slack"]),
        ("Microsoft Teams", ["teams-for-linux", "com.github.IsmaelMartinez.teams_for_linux"]),
        ("Zoom", ["zoom", "us.zoom.Zoom"]),
        ("Telegram", ["telegram-desktop", "Telegram", "org.telegram.desktop"]),
        ("Signal", ["signal-desktop", "org.signal.Signal"]),
        ("Thunderbird", ["thunderbird", "thunderbird-bin", "org.mozilla.Thunderbird"]),
        ("Spotify", ["spotify", "com.spotify.Client"]),
        ("VLC", ["vlc", "org.videolan.VLC"]),
        ("Steam", ["steam", "steamwebhelper", "com.valvesoftware.Steam"]),
        ("Minecraft Launcher", ["minecraft-launcher", "com.mojang.Minecraft"]),
        ("Modrinth App", ["ModrinthApp", "modrinth-app", "com.modrinth.ModrinthApp"]),
        ("Prism Launcher", ["prismlauncher", "org.prismlauncher.PrismLauncher"]),
        ("CurseForge", ["curseforge"]),
        ("ATLauncher", ["ATLauncher", "com.atlauncher.ATLauncher"]),
        ("Lunar Client", ["lunarclient"]),
        ("itch", ["itch", "io.itch.itch"]),
        ("Heroic Games Launcher", ["heroic", "com.heroicgameslauncher.hgl"]),
        ("Google Chrome", ["chrome", "google-chrome", "com.google.Chrome"]),
        ("Microsoft Edge", ["msedge", "microsoft-edge", "com.microsoft.Edge"]),
        ("Firefox", ["firefox", "firefox-bin", "firefox-esr", "org.mozilla.firefox"]),
        ("Opera", ["opera", "com.opera.Opera"]),
        ("Brave", ["brave", "brave-browser", "com.brave.Browser"]),
        ("Vivaldi", ["vivaldi-bin", "com.vivaldi.Vivaldi"]),
        ("Zen Browser", ["zen", "zen-bin", "app.zen_browser.zen"]),
    ];

    // Propres à Linux. Un gestionnaire de dossiers ou un terminal reste souvent ouvert sans fenêtre.
    private static readonly (AppTopic Topic, AppDefinition App)[] s_own =
    [
        Software("Lutris", "lutris", "net.lutris.Lutris"),
        Software("Bottles", "bottles", "com.usebottles.bottles"),
        Windowed("Chromium", null, "chromium", "chromium-browser", "org.chromium.Chromium"),
        Windowed("LibreWolf", null, "librewolf", "io.gitlab.librewolf-community"),
        Windowed("Cachy Browser", null, "cachy-browser"),
        Windowed("Dolphin (dossiers)", "Dolphin (folders)", "dolphin", "org.kde.dolphin"),
        Windowed("Fichiers", "Files", "nautilus", "org.gnome.Nautilus"),
        Windowed("Nemo", null, "nemo"),
        Windowed("Thunar", null, "thunar"),
        Windowed("PCManFM", null, "pcmanfm", "pcmanfm-qt"),
        Windowed("COSMIC Files", null, "cosmic-files", "com.system76.CosmicFiles"),
        Windowed("Konsole", null, "konsole", "org.kde.konsole"),
        Windowed("Terminal", null, "gnome-terminal-server", "gnome-terminal", "org.gnome.Terminal", "xfce4-terminal"),
        Windowed("Ptyxis", null, "ptyxis", "org.gnome.Ptyxis"),
        Windowed("Console", null, "kgx", "org.gnome.Console"),
        Windowed("Alacritty", null, "alacritty"),
        Windowed("kitty", null, "kitty"),
        Windowed("foot", null, "foot", "footclient"),
        Windowed("Ghostty", null, "ghostty", "com.mitchellh.ghostty"),
        Windowed("WezTerm", null, "wezterm-gui", "org.wezfurlong.wezterm"),
        Windowed("Configuration du système", "System Settings", "systemsettings", "org.kde.systemsettings"),
        Windowed("Paramètres", "Settings", "gnome-control-center", "org.gnome.Settings"),
        Windowed("Discover", null, "plasma-discover", "org.kde.discover"),
        Windowed("Logiciels", "Software", "gnome-software", "org.gnome.Software"),
        Windowed("Agenda", "Calendar", "gnome-calendar", "org.gnome.Calendar"),
    ];

    // Le bureau lui-même : panneaux, lanceurs, notifications, écran verrouillé, et RedTime.
    private static readonly HashSet<string> s_desktop = new(StringComparer.OrdinalIgnoreCase)
    {
        "redtime", "redtime-ui",
        "plasmashell", "kwin_wayland", "kwin_x11", "krunner", "kded5", "kded6", "ksmserver", "kaccess", "ksplashqml",
        "kscreenlocker_greet", "polkit-kde-authentication-agent-1", "org_kde_powerdevil", "kwalletd5", "kwalletd6",
        "plasma-keyboard", "plasma-emojier", "spectacle",
        "gnome-shell", "mutter-x11-frames", "gnome-session-binary", "gcr-prompter", "zenity", "kdialog",
        "Xwayland", "Xorg", "Hyprland", "hyprlock", "hyprpaper", "hyprpolkitagent", "sway", "swaybar", "swaybg", "swaylock", "swaync",
        "swaynag", "niri", "i3", "i3bar", "i3lock", "waybar", "polybar", "quickshell", "eww", "ags", "rofi", "wofi", "fuzzel", "tofi",
        "walker", "dunst", "mako", "wlogout", "xfce4-panel", "xfdesktop", "xfwm4", "cinnamon", "cosmic-panel", "cosmic-comp",
        "cosmic-launcher", "fcitx5", "gamescope", "gamescopereaper", "gameoverlayui", "mangoapp",
    };

    private static readonly string[] s_desktopPrefixes = ["xdg-desktop-portal", "gsd-", "ibus-", "cosmic-applet", "cosmic-osd"];

    // Entre le bouton « Jouer » et le jeu : scripts, bac à sable, outils de Steam et de Proton.
    private static readonly HashSet<string> s_launchHelpers = new(StringComparer.OrdinalIgnoreCase)
    {
        "sh", "bash", "dash", "zsh", "fish", "busybox", "env", "coreutils", "reaper", "bwrap", "proton", "fossilize_replay",
        "gameoverlayui", "gamemoded", "xdg-dbus-proxy", "steam-launch-wrapper", "steam", "steamwebhelper", "zenity", "umu-run",
    };

    private static readonly string[] s_launchPrefixes = ["pressure-vessel", "pv-", "srt-", "steam-runtime", "python"];

    // Un même programme fait tourner des apps différentes.
    private static readonly string[] s_interpreters = ["python", "electron", "java", "gjs", "node", "perl", "ruby", "mono", "dotnet", "qml"];

    private static readonly HashSet<string> s_genericNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "app", "application", "apprun", "bin", "client", "game", "launch", "launcher", "main", "nw", "play", "run", "runner", "start",
        "sh", "bash", "dash", "zsh", "fish", "love", "pyrogenesis",
    };

    static LinuxApps()
    {
        var known = KnownApps.All.ToDictionary(k => k.App.Name);
        foreach (var (name, names) in s_shared)
        {
            var (topic, app) = known[name];
            Add((topic, app with { Matchers = [.. app.Matchers, .. names.Select(MatcherOf)] }), names);
        }

        foreach (var own in s_own)
        {
            Add(own, own.App.Matchers.Select(m => m.Value));
        }
    }

    /// <summary>Noms où une étoile remplace la version.</summary>
    public static IReadOnlyList<string> Patterns => s_patterns;

    public static IEnumerable<string> Names => s_names.Keys;

    public static (AppTopic Topic, AppDefinition App)? Find(ProcessDetails process) =>
        (process.PackageFamilyName is { } id && s_names.TryGetValue(id, out var known))
        || s_names.TryGetValue(Presets.PatternOf(process.ExeName) ?? process.ExeName, out known)
            ? known
            : null;

    public static bool IsPartOfDesktop(string program) => s_desktop.Contains(program) || StartsWithAny(program, s_desktopPrefixes);

    public static bool IsLaunchHelper(string program) => s_launchHelpers.Contains(program) || StartsWithAny(program, s_launchPrefixes);

    /// <summary>« python3.14 », « electron37 », « java » : le nom ne dit rien de l'app, et son chemin non plus.</summary>
    public static bool IsInterpreter(string program) =>
        Array.Exists(s_interpreters, name =>
            program.StartsWith(name, StringComparison.OrdinalIgnoreCase) && (program.Length == name.Length || !char.IsLetter(program[name.Length])))
        || program.Equals("javaw", StringComparison.OrdinalIgnoreCase);

    public static bool IsGenericName(string program) => s_genericNames.Contains(program) || IsInterpreter(program);

    private static void Add((AppTopic Topic, AppDefinition App) known, IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            s_names.Add(name, known);
            if (name.EndsWith('*'))
            {
                s_patterns.Add(name);
            }
        }
    }

    private static bool StartsWithAny(string text, string[] prefixes) =>
        Array.Exists(prefixes, prefix => text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static (AppTopic Topic, AppDefinition App) Software(string name, params string[] names) =>
        (AppTopic.Everyday, new AppDefinition(AppKind.Software, name, null, [.. names.Select(MatcherOf)]));

    private static (AppTopic Topic, AppDefinition App) Windowed(string name, string? englishName, params string[] names) =>
        (AppTopic.Everyday, new AppDefinition(AppKind.Software, name, null, [.. names.Select(MatcherOf)]) { NeedsWindow = true, EnglishName = englishName });

    // Un identifiant est un nom de domaine à l'envers : au moins deux points. « Ryujinx.Ava » est un programme.
    private static AppMatcher MatcherOf(string name) =>
        new(name.Count(c => c == '.') >= 2 ? MatcherType.Package : MatcherType.Exe, name);
}
