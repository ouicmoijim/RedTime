namespace RedTime.App;

/// <summary>Un genre de fichier proposé à l'enregistrement.</summary>
/// <param name="Extension">Sans point.</param>
public sealed record FileKind(string Title, string Extension);
