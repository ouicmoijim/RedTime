namespace RedTime.Core.Apps;

/// <summary>Sujet d'une app connue. Sert à proposer des groupes déjà remplis.</summary>
public enum AppTopic
{
    Photo,
    Design,
    Modeling,
    Video,
    Music,
    Office,
    Science,
    Code,
    Ai,

    /// <summary>Navigateur, messagerie, lecteur, boutique de jeux, outil de Windows : aucun groupe suggéré.</summary>
    Everyday,
    Emulator,
}

/// <summary>
/// Apps courantes et leurs programmes. Une étoile remplace la partie du nom qui change avec la version.
/// Un oubli n'est pas grave : l'app comptera quand même, sous le nom écrit dans son programme.
/// </summary>
internal static class KnownApps
{
    // Ne dépend ni de la version, ni du compilateur, ni de la carte graphique affichés dans le titre.
    // Fritchii | v5.7 | Clang 22.1.8 | Jeu (64-bit) | Nvidia
    private const string YuzuTitle = @"\| (?<game>[^|]+) \((?:32|64)-bit\)(?: \||$)";

    // Le titre est le nom du fichier : « Jeu (USA) [!] ». Les mentions entre parenthèses ne font pas partie du nom.
    private const string RomTags = @"(?: [(\[][^)\]]*[)\]])*";

    public static IReadOnlyList<(AppTopic Topic, AppDefinition App)> All { get; } =
    [
        // Émulateurs. Les formats de titre viennent du code source public de chacun.
        Emulator("Fritchii", ["lichii.exe"], YuzuTitle),
        Emulator(
            "yuzu",
            ["yuzu.exe", "yuzu_ea.exe"],

            // yuzu 1734 | Jeu (64-bit) | 1.0.0 | NVIDIA
            YuzuTitle,

            // Avant 2023 : yuzu 1230| Jeu | 1.0.0 | HEAD-abcdef
            @"^yuzu [^|]*\| (?<game>[^|]+?) \| [^|]*\| [^|]+$",

            // Early Access avant 2023 : yuzu 1230 | Jeu             .
            @"^yuzu [^|]*\| (?<game>[^|]+?) +\.$"),
        Emulator("Eden", ["eden.exe"], YuzuTitle),
        Emulator("Citron", ["citron.exe"], YuzuTitle),
        Emulator("suyu", ["suyu.exe"], YuzuTitle),
        Emulator("Sudachi", ["sudachi.exe"], YuzuTitle),

        // Ryujinx 1.1.1215 - Jeu v1.0.0 (0100000000010000) (64-bit)
        Emulator(
            "Ryujinx",
            ["Ryujinx.exe", "Ryujinx.Ava.exe"],
            @"^Ryujinx .*?- (?<game>.+?)(?: v[\w.]+)? \([0-9A-Fa-f]{16}\)"),

        // Dolphin 2503 | JIT64 DC | Vulkan | HLE | Jeu (GLMP01)
        Emulator("Dolphin", ["Dolphin.exe"], @"^Dolphin .*\| (?:HLE|LLE) \| (?<game>.+?)(?: \([A-Z0-9]{4,6}\b[^)]*\))?$"),

        // Cemu 2.4 - FPS: 59.94 [Vulkan] [NVIDIA GPU] [TitleId: 00050000-101c9500] Jeu [US v208]
        Emulator(
            "Cemu",
            ["Cemu.exe"],
            @"\[TitleId: [0-9A-Fa-f]{8}-[0-9A-Fa-f]{8}\](?: \[Online[^\]]*\])? (?<game>.+) \[(?:[A-Z]{2} )?v\d+\]"),

        // Azahar 2120 | Jeu, et pour une fenêtre séparée : Azahar 2120 | Jeu | Primary Window
        Emulator(
            "Azahar",
            ["azahar.exe", "lime3ds.exe", "lime3ds-gui.exe"],
            @"^(?:Azahar|Lime3DS) [^|]*\| (?<game>[^|]+?)(?: \| [^|]+)?$"),
        Emulator("Citra", ["citra-qt.exe"], @"^Citra [^|]*\| (?<game>[^|]+?)(?: \| [^|]+)?$"),

        // mGBA - Jeu (60 fps) - 0.10.3
        Emulator("mGBA", ["mGBA.exe"], @"^mGBA - (?<game>.+?)(?: -  .+?)?(?: \([\d.,]+ [^)]*\))? - \S+$"),
        Emulator("melonDS", ["melonDS.exe"]),
        Emulator("DeSmuME", ["DeSmuME*.exe"]),

        // Jeu.gba - VisualBoyAdvance-M 2.1.8
        Emulator("VisualBoyAdvance-M", ["visualboyadvance-m.exe"], $@"^(?<game>.+?){RomTags}(?:\.\w{{2,3}})? - VisualBoyAdvance-M "),

        // Le titre est le nom du jeu, sans rien d'autre. Les autres fenêtres portent le nom de l'émulateur.
        Emulator("PCSX2", ["pcsx2-qt.exe", "pcsx2-qtx64*.exe", "pcsx2.exe"], "^(?!Log Window)(?<game>.+)$"),
        Emulator("DuckStation", ["duckstation-*.exe"], "^(?!Log Window|TTY )(?<game>.+)$"),

        // FPS: 59.94 | Vulkan | 0.0.34 | Jeu [BLUS30443]
        Emulator("RPCS3", ["rpcs3.exe"], @"\| (?<game>[^|]+) \[[A-Z]{4}\d{5}\]"),

        // PPSSPP v1.18.1 - ULUS10041 : Jeu
        Emulator("PPSSPP", ["PPSSPPWindows64.exe", "PPSSPPWindows.exe"], @"^PPSSPP .*? - (?:\w+ : )?(?<game>.+?)(?: \(instance: \d+\))?$"),

        // shadPS4 v0.9.0 | CUSA00001 - Jeu <01.00>
        Emulator("shadPS4", ["shadPS4.exe"], "^shadPS4 [^|]*\\| \\w+ - (?<game>.+?)(?: <[^>]*>)?$"),

        // Vita3K v0.2.0 | Jeu (PCSE00001) | Vulkan | 60 FPS
        Emulator("Vita3K", ["Vita3K.exe"], @"(?:^|\| )(?<game>[^|]+) \(PCS[A-Z]\d{5}\)"),
        Emulator("xemu", ["xemu.exe"]),

        // xenia-canary | [4D5307E6 v1.0] Jeu <Vulkan> | 60.00 FPS
        Emulator("Xenia", ["xenia.exe", "xenia_canary.exe"], @"\| \[[0-9A-F]{8}[^\]]*\] (?<game>.+?) <[^>]*>"),
        Emulator("Flycast", ["flycast.exe"], "^Flycast - (?!mouse capture$)(?<game>.+)$"),
        Emulator("Snes9x", ["snes9x*.exe"], $"^(?<game>.+?){RomTags} - Snes9x "),
        Emulator("bsnes", ["bsnes.exe"]),

        // Mesen - Jeu - 512x480 (2x, None)
        Emulator("Mesen", ["Mesen.exe"], $@"^Mesen - (?<game>.+?){RomTags}(?: - \d+x\d+ \(.*\))?$"),

        // FCEUX 2.6.6: Jeu
        Emulator("FCEUX", ["fceux*.exe"], $@"^FCEUX [^:]*: (?<game>.+?){RomTags}(?: Playing: .*)?$"),
        Emulator("Project64", ["Project64.exe"], $"^(?<game>.+?){RomTags} - Project64"),
        Emulator("RMG", ["RMG.exe"], $"^(?<game>.+?){RomTags} - Rosalie's Mupen GUI"),

        // Jeu [SNES] - BizHawk
        Emulator("BizHawk", ["EmuHawk.exe"], $@"^(?:\([^)]* fps\) - )?(?<game>.+?){RomTags} \[[^\]]+\] - .*BizHawk"),

        // Leur titre ne donne pas le jeu : le temps reste sur l'émulateur.
        Emulator("RetroArch", ["retroarch.exe"]),
        Emulator("BlueStacks", ["HD-Player.exe"]),
        Emulator("LDPlayer", ["dnplayer.exe"]),

        // Photo
        Software(AppTopic.Photo, "Lightroom Classic", "Lightroom.exe"),
        Software(AppTopic.Photo, "darktable", "darktable.exe"),
        Software(AppTopic.Photo, "RawTherapee", "rawtherapee.exe"),
        Software(AppTopic.Photo, "Capture One", "CaptureOne.exe", "Capture One.exe"),
        Software(AppTopic.Photo, "DxO PhotoLab", "DxO.PhotoLab.exe", "DxO PhotoLab*.exe"),
        Software(AppTopic.Photo, "Luminar Neo", "Luminar Neo.exe"),
        Software(AppTopic.Photo, "ON1 Photo RAW", "ON1 Photo RAW*.exe"),
        Software(AppTopic.Photo, "Photo Mechanic", "Photo Mechanic*.exe"),
        Software(AppTopic.Photo, "Topaz Photo", "Topaz Photo*.exe"),
        Software(AppTopic.Photo, "Adobe Bridge", "Adobe Bridge.exe"),
        Software(AppTopic.Photo, "Photoshop", "Photoshop.exe"),

        // Dessin et mise en page. Affinity est une app du Store : son chemin change à chaque mise à jour, pas son paquet.
        Software(AppTopic.Design, "Affinity", "Canva.Affinity_8a0j1tnjnt4a4"),
        Software(AppTopic.Design, "Illustrator", "Illustrator.exe"),
        Software(AppTopic.Design, "InDesign", "InDesign.exe"),
        Software(AppTopic.Design, "Figma", "Figma.exe"),
        Software(AppTopic.Design, "Canva", "Canva.exe"),
        Software(AppTopic.Design, "Krita", "krita.exe"),
        Software(AppTopic.Design, "GIMP", "gimp*.exe"),
        Software(AppTopic.Design, "Paint.NET", "PaintDotNet.exe"),
        Software(AppTopic.Design, "Clip Studio Paint", "CLIPStudioPaint.exe"),
        Software(AppTopic.Design, "PaintTool SAI", "sai.exe", "sai2.exe"),
        Software(AppTopic.Design, "Inkscape", "inkscape.exe"),
        Software(AppTopic.Design, "CorelDRAW", "CorelDRW.exe"),
        Software(AppTopic.Design, "Rebelle", "Rebelle*.exe"),
        Software(AppTopic.Design, "Aseprite", "Aseprite.exe"),

        // 3D et fabrication
        Software(AppTopic.Modeling, "Blender", "blender.exe"),
        Software(AppTopic.Modeling, "Maya", "maya.exe"),
        Software(AppTopic.Modeling, "3ds Max", "3dsmax.exe"),
        Software(AppTopic.Modeling, "Cinema 4D", "Cinema 4D.exe"),
        Software(AppTopic.Modeling, "ZBrush", "ZBrush.exe"),
        Software(AppTopic.Modeling, "Houdini", "houdini.exe", "houdinifx.exe", "houdinicore.exe"),
        Software(AppTopic.Modeling, "Substance 3D Painter", "Adobe Substance 3D Painter.exe"),
        Software(AppTopic.Modeling, "SketchUp", "SketchUp.exe"),
        Software(AppTopic.Modeling, "Rhino", "Rhino.exe"),
        Software(AppTopic.Modeling, "SOLIDWORKS", "SLDWORKS.exe"),
        Software(AppTopic.Modeling, "Fusion", "Fusion360.exe"),
        Software(AppTopic.Modeling, "AutoCAD", "acad.exe"),
        Software(AppTopic.Modeling, "Revit", "Revit.exe"),
        Software(AppTopic.Modeling, "Inventor", "Inventor.exe"),
        Software(AppTopic.Modeling, "CATIA", "CNEXT.exe"),
        Software(AppTopic.Modeling, "FreeCAD", "FreeCAD.exe"),
        Software(AppTopic.Modeling, "UltiMaker Cura", "UltiMaker-Cura.exe"),
        Software(AppTopic.Modeling, "PrusaSlicer", "prusa-slicer.exe"),
        Software(AppTopic.Modeling, "Bambu Studio", "bambu-studio.exe"),
        Software(AppTopic.Modeling, "OrcaSlicer", "orca-slicer.exe"),

        // Vidéo
        Software(AppTopic.Video, "DaVinci Resolve", "Resolve.exe"),
        Software(AppTopic.Video, "Premiere Pro", "Adobe Premiere Pro.exe"),
        Software(AppTopic.Video, "After Effects", "AfterFX.exe"),
        Software(AppTopic.Video, "CapCut", "CapCut.exe"),
        Software(AppTopic.Video, "VEGAS Pro", "vegas*.exe"),
        Software(AppTopic.Video, "Kdenlive", "kdenlive.exe"),
        Software(AppTopic.Video, "Shotcut", "shotcut.exe"),
        Software(AppTopic.Video, "OBS Studio", "obs64.exe"),

        // Musique
        Software(AppTopic.Music, "Ableton Live", "Ableton Live*.exe"),
        Software(AppTopic.Music, "FL Studio", "FL64.exe", "FL.exe"),
        Software(AppTopic.Music, "REAPER", "reaper.exe"),
        Software(AppTopic.Music, "Cubase", "Cubase*.exe"),
        Software(AppTopic.Music, "Studio One", "Studio One.exe"),
        Software(AppTopic.Music, "Bitwig Studio", "Bitwig Studio.exe"),
        Software(AppTopic.Music, "Pro Tools", "ProTools.exe"),
        Software(AppTopic.Music, "Audacity", "Audacity.exe"),
        Software(AppTopic.Music, "Adobe Audition", "Adobe Audition.exe"),
        Software(AppTopic.Music, "MuseScore", "MuseScore*.exe"),
        Software(AppTopic.Music, "Guitar Pro", "GuitarPro*.exe"),

        // Bureau et notes
        Software(AppTopic.Office, "Word", "WINWORD.EXE"),
        Software(AppTopic.Office, "Excel", "EXCEL.EXE"),
        Software(AppTopic.Office, "PowerPoint", "POWERPNT.EXE"),
        Software(AppTopic.Office, "OneNote", "ONENOTE.EXE"),
        Software(AppTopic.Office, "Access", "MSACCESS.EXE"),
        Software(AppTopic.Office, "LibreOffice", "soffice.bin"),
        Software(AppTopic.Office, "Adobe Acrobat", "Acrobat.exe", "AcroRd32.exe"),
        Software(AppTopic.Office, "Notion", "Notion.exe"),
        Software(AppTopic.Office, "Obsidian", "Obsidian.exe"),
        Software(AppTopic.Office, "Logseq", "Logseq.exe"),
        Software(AppTopic.Office, "Evernote", "Evernote.exe"),
        Software(AppTopic.Office, "Anki", "anki.exe"),
        Software(AppTopic.Office, "Zotero", "zotero.exe"),
        Software(AppTopic.Office, "Scrivener", "Scrivener.exe"),

        // Sciences. MATLAB.exe porte le calcul et la fenêtre principale; MATLABWindow.exe, fourni avec lui, en affiche d'autres.
        Software(AppTopic.Science, "MATLAB", "MATLAB.exe", "MATLABWindow.exe"),
        Software(AppTopic.Science, "Mathematica", "WolframNB.exe", "Mathematica.exe"),
        Software(AppTopic.Science, "LabVIEW", "LabVIEW.exe"),
        Software(AppTopic.Science, "GeoGebra", "GeoGebra.exe"),
        Software(AppTopic.Science, "RStudio", "rstudio.exe"),
        Software(AppTopic.Science, "LTspice", "LTspice.exe"),
        Software(AppTopic.Science, "KiCad", "kicad.exe"),

        // Programmation et création de jeux
        Software(AppTopic.Code, "Visual Studio Code", "Code.exe"),
        Software(AppTopic.Code, "Visual Studio", "devenv.exe"),
        Software(AppTopic.Code, "IntelliJ IDEA", "idea64.exe"),
        Software(AppTopic.Code, "PyCharm", "pycharm64.exe"),
        Software(AppTopic.Code, "WebStorm", "webstorm64.exe"),
        Software(AppTopic.Code, "Rider", "rider64.exe"),
        Software(AppTopic.Code, "CLion", "clion64.exe"),
        Software(AppTopic.Code, "PhpStorm", "phpstorm64.exe"),
        Software(AppTopic.Code, "GoLand", "goland64.exe"),
        Software(AppTopic.Code, "RustRover", "rustrover64.exe"),
        Software(AppTopic.Code, "Android Studio", "studio64.exe"),
        Software(AppTopic.Code, "Eclipse", "eclipse.exe"),
        Software(AppTopic.Code, "Sublime Text", "sublime_text.exe"),
        Software(AppTopic.Code, "Notepad++", "notepad++.exe"),
        Software(AppTopic.Code, "Zed", "Zed.exe"),
        Software(AppTopic.Code, "Arduino IDE", "Arduino IDE.exe"),
        Software(AppTopic.Code, "Unity", "Unity.exe"),
        Software(AppTopic.Code, "Unreal Editor", "UnrealEditor.exe", "UE4Editor.exe"),
        Software(AppTopic.Code, "Godot", "Godot*.exe"),
        Software(AppTopic.Code, "GameMaker", "GameMaker.exe"),
        Software(AppTopic.Code, "Roblox Studio", "RobloxStudioBeta.exe"),

        // Intelligence artificielle
        Software(AppTopic.Ai, "Claude", "Claude_pzs8sxrjxfjjc", "Claude.exe"),
        Software(AppTopic.Ai, "ChatGPT", "OpenAI.ChatGPT-Desktop_2p2nqsd0c76g0", "ChatGPT.exe"),
        Software(AppTopic.Ai, "Copilot", "Microsoft.Copilot_8wekyb3d8bbwe"),
        Software(AppTopic.Ai, "Perplexity", "Perplexity.exe"),
        Software(AppTopic.Ai, "LM Studio", "LM Studio.exe"),
        Software(AppTopic.Ai, "Ollama", "ollama app.exe"),
        Software(AppTopic.Ai, "Jan", "Jan.exe"),
        Software(AppTopic.Ai, "Msty", "Msty.exe", "MstyStudio.exe"),
        Software(AppTopic.Ai, "ComfyUI", "ComfyUI.exe"),
        Software(AppTopic.Ai, "Cursor", "Cursor.exe"),
        Software(AppTopic.Ai, "Windsurf", "Windsurf.exe"),

        // Quotidien
        Software(AppTopic.Everyday, "Discord", "Discord.exe"),
        Software(AppTopic.Everyday, "Slack", "slack.exe"),
        Software(AppTopic.Everyday, "Microsoft Teams", "ms-teams.exe"),
        Software(AppTopic.Everyday, "Zoom", "Zoom.exe"),
        Software(AppTopic.Everyday, "Telegram", "Telegram.exe"),
        Software(AppTopic.Everyday, "WhatsApp", "5319275A.WhatsAppDesktop_cv1g1gvanyjgm"),
        Software(AppTopic.Everyday, "Signal", "Signal.exe"),
        Software(AppTopic.Everyday, "Outlook", "OUTLOOK.EXE", "olk.exe"),
        Software(AppTopic.Everyday, "Thunderbird", "thunderbird.exe"),
        Software(AppTopic.Everyday, "Spotify", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0", "Spotify.exe"),
        Software(AppTopic.Everyday, "VLC", "vlc.exe"),

        // Leur écran s'ouvre dans le navigateur : sans fenêtre à eux, ils n'ont que du temps ouvert.
        Software(AppTopic.Everyday, "uTorrent Web", "utweb.exe"),
        Software(AppTopic.Everyday, "BitTorrent Web", "btweb.exe"),

        // Boutiques et lanceurs. Les jeux qu'ils ouvrent ont leur propre fiche.
        Software(AppTopic.Everyday, "Steam", "steam.exe", "steamwebhelper.exe"),
        Software(AppTopic.Everyday, "Epic Games Launcher", "EpicGamesLauncher.exe", "EpicWebHelper.exe"),
        Software(AppTopic.Everyday, "GOG Galaxy", "GalaxyClient.exe", "GalaxyClient Helper.exe"),
        Software(AppTopic.Everyday, "EA", "EADesktop.exe"),
        Software(AppTopic.Everyday, "Ubisoft Connect", "upc.exe", "UbisoftConnect.exe"),
        Software(AppTopic.Everyday, "Battle.net", "Battle.net.exe"),
        Software(AppTopic.Everyday, "Riot Client", "Riot Client.exe", "RiotClientServices.exe", "RiotClientUx.exe", "RiotClientUxRender.exe"),
        Software(AppTopic.Everyday, "League of Legends (client)", "LeagueClient.exe", "LeagueClientUx.exe", "LeagueClientUxRender.exe"),
        Software(AppTopic.Everyday, "Minecraft Launcher", "MinecraftLauncher.exe"),
        Software(AppTopic.Everyday, "Modrinth App", "Modrinth App.exe"),
        Software(AppTopic.Everyday, "Prism Launcher", "prismlauncher.exe"),
        Software(AppTopic.Everyday, "CurseForge", "CurseForge.exe"),
        Software(AppTopic.Everyday, "ATLauncher", "ATLauncher.exe"),
        Software(AppTopic.Everyday, "Lunar Client", "Lunar Client.exe"),
        Software(AppTopic.Everyday, "HoYoPlay", "HYP.exe"),
        Software(AppTopic.Everyday, "itch", "itch.exe"),
        Software(AppTopic.Everyday, "Heroic Games Launcher", "Heroic.exe"),
        Software(AppTopic.Everyday, "Playnite", "Playnite.DesktopApp.exe", "Playnite.FullscreenApp.exe"),

        // Un navigateur se garde souvent prêt en arrière-plan : seules ses fenêtres disent qu'il est ouvert.
        Windowed("Google Chrome", null, "chrome.exe"),
        Windowed("Microsoft Edge", null, "msedge.exe"),
        Windowed("Firefox", null, "firefox.exe"),
        Windowed("Opera", null, "opera.exe"),
        Windowed("Brave", null, "brave.exe"),
        Windowed("Vivaldi", null, "vivaldi.exe"),
        Windowed("Zen Browser", null, "zen.exe"),
        Windowed("Comet", null, "comet.exe"),

        // Windows. L'Explorateur porte aussi le bureau et la barre des tâches : seuls ses dossiers comptent.
        Windowed("Explorateur de fichiers", "File Explorer", "explorer.exe"),
        Windowed("Paramètres de Windows", "Windows Settings", "SystemSettings.exe"),
        Windowed("Gestionnaire des tâches", "Task Manager", "Taskmgr.exe"),
        Windowed("Terminal", null, "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "WindowsTerminal.exe"),
        Windowed("Invite de commandes", "Command Prompt", "cmd.exe"),
        Windowed("PowerShell", null, "powershell.exe", "pwsh.exe"),
        Windowed("PowerShell ISE", null, "powershell_ise.exe"),
        Windowed("Bloc-notes", "Notepad", "Microsoft.WindowsNotepad_8wekyb3d8bbwe", "notepad.exe"),
        Windowed("Paint", null, "Microsoft.Paint_8wekyb3d8bbwe", "mspaint.exe"),
        Windowed("Calculatrice", "Calculator", "Microsoft.WindowsCalculator_8wekyb3d8bbwe"),
        Windowed("Photos", null, "Microsoft.Windows.Photos_8wekyb3d8bbwe"),
        Windowed("Capture d'écran", "Snipping Tool", "Microsoft.ScreenSketch_8wekyb3d8bbwe", "SnippingTool.exe"),
        Windowed("Lecteur multimédia", "Media Player", "Microsoft.ZuneMusic_8wekyb3d8bbwe"),
        Windowed("Mobile connecté", "Phone Link", "Microsoft.YourPhone_8wekyb3d8bbwe"),
        Windowed("Microsoft Store", null, "Microsoft.WindowsStore_8wekyb3d8bbwe"),
        Windowed("Xbox", null, "Microsoft.GamingApp_8wekyb3d8bbwe", "XboxPcApp.exe"),
        Windowed("Éditeur du Registre", "Registry Editor", "regedit.exe"),
        Windowed("Outils d'administration", "Administrative Tools", "mmc.exe"),
        Windowed("Moniteur de ressources", "Resource Monitor", "perfmon.exe", "resmon.exe"),
        Windowed("Bureau à distance", "Remote Desktop", "mstsc.exe"),
        Windowed("Table des caractères", "Character Map", "charmap.exe"),
        Windowed("Informations système", "System Information", "msinfo32.exe"),
        Windowed("Diagnostic DirectX", "DirectX Diagnostic Tool", "dxdiag.exe"),
        Windowed("Nettoyage de disque", "Disk Cleanup", "cleanmgr.exe"),
    ];

    /// <summary>
    /// Jeux courants vendus ailleurs que sur Steam, ou dont le dossier ne donne pas le nom. Un jeu lancé
    /// depuis Steam garde sa fiche Steam.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Games { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["League of Legends.exe"] = "League of Legends",
        ["VALORANT.exe"] = "VALORANT",
        ["VALORANT-Win64-Shipping.exe"] = "VALORANT",
        ["LoR.exe"] = "Legends of Runeterra",
        ["Lion-Win64-Shipping.exe"] = "2XKO",
        ["FortniteClient-Win64-Shipping.exe"] = "Fortnite",
        ["RocketLeague.exe"] = "Rocket League",
        ["FallGuys_client_game.exe"] = "Fall Guys",
        ["RobloxPlayerBeta.exe"] = "Roblox",
        ["Minecraft.Windows.exe"] = "Minecraft",
        ["Dungeons-Win64-Shipping.exe"] = "Minecraft Dungeons",
        ["GenshinImpact.exe"] = "Genshin Impact",
        ["StarRail.exe"] = "Honkai: Star Rail",
        ["ZenlessZoneZero.exe"] = "Zenless Zone Zero",
        ["BH3.exe"] = "Honkai Impact 3rd",
        ["Wuthering Waves.exe"] = "Wuthering Waves",
        ["Endfield.exe"] = "Arknights: Endfield",
        ["Wow.exe"] = "World of Warcraft",
        ["Wow-64.exe"] = "World of Warcraft",
        ["WowClassic.exe"] = "World of Warcraft Classic",
        ["Overwatch.exe"] = "Overwatch",
        ["Hearthstone.exe"] = "Hearthstone",
        ["Diablo IV.exe"] = "Diablo IV",
        ["Diablo III64.exe"] = "Diablo III",
        ["DiabloImmortal.exe"] = "Diablo Immortal",
        ["D2R.exe"] = "Diablo II: Resurrected",
        ["SC2_x64.exe"] = "StarCraft II",
        ["HeroesOfTheStorm_x64.exe"] = "Heroes of the Storm",
        ["Warcraft III.exe"] = "Warcraft III: Reforged",
        ["cod.exe"] = "Call of Duty",
        ["FC25.exe"] = "EA SPORTS FC 25",
        ["FC26.exe"] = "EA SPORTS FC 26",
        ["TS4_x64.exe"] = "The Sims 4",
        ["r5apex.exe"] = "Apex Legends",
        ["r5apex_dx12.exe"] = "Apex Legends",
        ["bf6.exe"] = "Battlefield 6",
        ["GTA5.exe"] = "Grand Theft Auto V",
        ["GTA5_Enhanced.exe"] = "Grand Theft Auto V",
        ["RDR2.exe"] = "Red Dead Redemption 2",
        ["osu!.exe"] = "osu!",
        ["EscapeFromTarkov.exe"] = "Escape from Tarkov",
        ["StarCitizen.exe"] = "Star Citizen",
        ["RuneLite.exe"] = "Old School RuneScape",
        ["osclient.exe"] = "Old School RuneScape",
        ["ffxiv_dx11.exe"] = "FINAL FANTASY XIV",
        ["Gw2-64.exe"] = "Guild Wars 2",
        ["LOSTARK.exe"] = "Lost Ark",
        ["aces.exe"] = "War Thunder",
        ["WorldOfTanks.exe"] = "World of Tanks",
        ["exefile.exe"] = "EVE Online",
        ["Albion-Online.exe"] = "Albion Online",
        ["HytaleClient.exe"] = "Hytale",
    };

    private static (AppTopic Topic, AppDefinition App) Emulator(string name, string[] programs, params string[] patterns) =>
        (AppTopic.Emulator, new AppDefinition(AppKind.Emulator, name, null, Matchers(programs)) { TitlePatterns = patterns });

    private static (AppTopic Topic, AppDefinition App) Software(AppTopic topic, string name, params string[] programs) =>
        (topic, new AppDefinition(AppKind.Software, name, null, Matchers(programs)));

    private static (AppTopic Topic, AppDefinition App) Windowed(string name, string? englishName, params string[] programs) =>
        (AppTopic.Everyday, new AppDefinition(AppKind.Software, name, null, Matchers(programs)) { NeedsWindow = true, EnglishName = englishName });

    // Tout ce qui n'est pas un nom de programme est un paquet du Store.
    private static AppMatcher[] Matchers(string[] programs) => Array.ConvertAll(programs, p => new AppMatcher(
        p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)
            ? MatcherType.Exe
            : MatcherType.Package,
        p));
}
