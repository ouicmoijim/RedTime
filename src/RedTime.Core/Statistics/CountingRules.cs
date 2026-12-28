using RedTime.Core.Apps;

namespace RedTime.Core.Statistics;

/// <summary>
/// Choisit la mesure qui compte. Un jeu compte tant qu'il est ouvert. Un logiciel suit le réglage
/// général. Un choix fait pour une app l'emporte toujours.
/// </summary>
public sealed record CountingRules(CountingMode Software)
{
    public static readonly CountingRules Default = new(CountingMode.Active);

    public CountingMode ModeOf(TrackedApp app) =>
        app.Counting ?? (app.Kind == AppKind.Software ? Software : CountingMode.Open);
}
