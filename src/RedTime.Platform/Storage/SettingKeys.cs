using System.Globalization;
using RedTime.Core;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.Platform.Storage;

/// <summary>Ce que la fenêtre anime.</summary>
public enum AnimationLevel
{
    /// <summary>L'ouverture des pages, et quelques animations permanentes.</summary>
    All,

    /// <summary>Seulement l'ouverture des pages et les changements.</summary>
    Opening,

    None,
}

/// <summary>Réglages lus par les deux programmes, avec leur valeur par défaut.</summary>
public static class SettingKeys
{
    public const string TrayHintShown = "tray_hint_shown";

    private const string Paused = "paused";
    private const string RestoreFrom = "restore_from";
    private const string IdleThreshold = "idle_threshold_seconds";
    private const string Never = "never";
    private const string WeekStart = "week_start";
    private const string ChecksUpdates = "checks_updates";
    private const string LastUpdateCheck = "last_update_check_utc";
    private const string LanguageKey = "language";
    private const string Animations = "animations";
    private const string Essential = "essential";

    /// <summary>Délai sans clavier ni souris après lequel un logiciel cesse de compter, ou <c>null</c> pour jamais.</summary>
    public static TimeSpan? GetIdleThreshold(this SettingsStore settings) =>
        settings.Get(IdleThreshold) switch
        {
            Never => null,
            var text when int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds > 0
                => TimeSpan.FromSeconds(seconds),
            _ => TimeSpan.FromMinutes(5),
        };

    /// <summary>Ne vaut que pour la suite : le temps déjà enregistré ne change pas.</summary>
    public static void SetIdleThreshold(this SettingsStore settings, TimeSpan? threshold) =>
        settings.Set(IdleThreshold, threshold is { } delay ? ((int)delay.TotalSeconds).ToString(CultureInfo.InvariantCulture) : Never);

    /// <summary>L'utilisateur a suspendu le suivi. Oublié au redémarrage de RedTime, pour ne pas perdre des jours.</summary>
    public static bool IsPaused(this SettingsStore settings) => settings.Get(Paused) == "1";

    public static void SetPaused(this SettingsStore settings, bool paused) => settings.Set(Paused, paused ? "1" : "0");

    /// <summary>Copie que l'agent doit remettre en place, ou <c>null</c>.</summary>
    public static string? GetRestoreFrom(this SettingsStore settings) =>
        settings.Get(RestoreFrom) is { Length: > 0 } name ? name : null;

    public static void SetRestoreFrom(this SettingsStore settings, string? name) => settings.Set(RestoreFrom, name ?? string.Empty);

    /// <summary>Premier jour de la semaine : lundi, sauf choix contraire.</summary>
    public static DayOfWeek GetWeekStart(this SettingsStore settings) =>
        settings.Get(WeekStart) switch
        {
            "sunday" => DayOfWeek.Sunday,
            "saturday" => DayOfWeek.Saturday,
            _ => DayOfWeek.Monday,
        };

    public static void SetWeekStart(this SettingsStore settings, DayOfWeek day) =>
        settings.Set(WeekStart, day switch
        {
            DayOfWeek.Sunday => "sunday",
            DayOfWeek.Saturday => "saturday",
            _ => "monday",
        });

    public static AnimationLevel GetAnimations(this SettingsStore settings) =>
        settings.Get(Animations) switch
        {
            "opening" => AnimationLevel.Opening,
            "none" => AnimationLevel.None,
            _ => AnimationLevel.All,
        };

    public static void SetAnimations(this SettingsStore settings, AnimationLevel level) =>
        settings.Set(Animations, level switch
        {
            AnimationLevel.Opening => "opening",
            AnimationLevel.None => "none",
            _ => "all",
        });

    /// <summary>L'accueil ne montre que l'app active, le temps d'écran du jour et le graphique.</summary>
    public static bool IsEssential(this SettingsStore settings) => settings.Get(Essential) == "1";

    public static void SetEssential(this SettingsStore settings, bool value) => settings.Set(Essential, value ? "1" : "0");

    /// <summary>Chercher une nouvelle version à l'ouverture de la fenêtre. Faux tant que l'utilisateur ne l'a pas permis.</summary>
    public static bool GetChecksUpdates(this SettingsStore settings) => settings.Get(ChecksUpdates) == "1";

    public static void SetChecksUpdates(this SettingsStore settings, bool value) => settings.Set(ChecksUpdates, value ? "1" : "0");

    public static DateTimeOffset GetLastUpdateCheck(this SettingsStore settings) =>
        long.TryParse(settings.Get(LastUpdateCheck), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : DateTimeOffset.UnixEpoch;

    public static void SetLastUpdateCheck(this SettingsStore settings, DateTimeOffset date) =>
        settings.Set(LastUpdateCheck, date.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));

    /// <summary>Langue choisie, « fr » ou « en », ou <c>null</c> pour suivre celle de Windows.</summary>
    public static string? GetLanguage(this SettingsStore settings) =>
        settings.Get(LanguageKey) is "fr" or "en" ? settings.Get(LanguageKey) : null;

    public static void SetLanguage(this SettingsStore settings, string? language) =>
        settings.Set(LanguageKey, language ?? "auto");

    /// <summary>Applique la langue choisie aux textes de ce programme.</summary>
    public static void ApplyLanguage(this SettingsStore settings) =>
        Language.IsFrench = settings.GetLanguage() is { } language ? language == "fr" : WindowsLanguage.IsFrench;
}
