using System.Globalization;
using RedTime.Core;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.Platform.Storage;

/// <summary>Réglages lus par les deux programmes, avec leur valeur par défaut.</summary>
public static class SettingKeys
{
    public const string TrayHintShown = "tray_hint_shown";

    private const string IdleThreshold = "idle_threshold_seconds";
    private const string SoftwareCounting = "software_counting";
    private const string LanguageKey = "language";
    private const string Open = "open";
    private const string Active = "active";

    public static TimeSpan GetIdleThreshold(this SettingsStore settings) =>
        int.TryParse(settings.Get(IdleThreshold), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds > 0
            ? TimeSpan.FromSeconds(seconds)
            : TimeSpan.FromMinutes(5);

    public static CountingRules GetCountingRules(this SettingsStore settings) =>
        settings.Get(SoftwareCounting) is { } mode ? new CountingRules(ParseMode(mode)) : CountingRules.Default;

    public static void SetCountingRules(this SettingsStore settings, CountingRules rules) =>
        settings.Set(SoftwareCounting, ToText(rules.Software));

    /// <summary>Langue choisie, « fr » ou « en », ou <c>null</c> pour suivre celle de Windows.</summary>
    public static string? GetLanguage(this SettingsStore settings) =>
        settings.Get(LanguageKey) is "fr" or "en" ? settings.Get(LanguageKey) : null;

    public static void SetLanguage(this SettingsStore settings, string? language) =>
        settings.Set(LanguageKey, language ?? "auto");

    /// <summary>Applique la langue choisie aux textes de ce programme.</summary>
    public static void ApplyLanguage(this SettingsStore settings) =>
        Language.IsFrench = settings.GetLanguage() is { } language ? language == "fr" : WindowsLanguage.IsFrench;

    internal static CountingMode ParseMode(string text) => text == Open ? CountingMode.Open : CountingMode.Active;

    internal static string ToText(CountingMode mode) => mode == CountingMode.Open ? Open : Active;
}
