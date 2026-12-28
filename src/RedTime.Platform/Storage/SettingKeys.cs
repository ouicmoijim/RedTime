using System.Globalization;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.Platform.Storage;

/// <summary>Réglages lus par les deux programmes, avec leur valeur par défaut.</summary>
public static class SettingKeys
{
    public const string TrayHintShown = "tray_hint_shown";

    private const string IdleThreshold = "idle_threshold_seconds";
    private const string SoftwareCounting = "software_counting";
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

    internal static CountingMode ParseMode(string text) => text == Open ? CountingMode.Open : CountingMode.Active;

    internal static string ToText(CountingMode mode) => mode == CountingMode.Open ? Open : Active;
}
