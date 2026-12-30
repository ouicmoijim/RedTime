namespace RedTime.App;

/// <summary>Sous Linux, RedTime se met à jour avec le reste du système. Elle ne cherche rien par elle-même.</summary>
public sealed class Updates(AppServices services)
{
    /// <summary>La même page sert sous Windows, où ce réglage existe.</summary>
    public bool ChecksOnOpen => services is null;
}
