namespace RedTime.Core;

/// <summary>Langue des textes affichés, la même pour les deux programmes.</summary>
public static class Language
{
    public static bool IsFrench { get; set; } = true;

    public static string Pick(string french, string english) => IsFrench ? french : english;
}
