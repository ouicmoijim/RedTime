namespace RedTime.Platform;

public enum InstanceRole
{
    Agent,
    Ui,
}

/// <summary>Messages échangés entre l'agent et la fenêtre.</summary>
public enum InstanceCommand
{
    /// <summary>Vers l'agent : ouvrir la fenêtre. Vers la fenêtre : passer au premier plan.</summary>
    Show = 1,

    /// <summary>Vers l'agent : l'utilisateur vient de fermer la fenêtre.</summary>
    UiClosed = 2,

    /// <summary>Vers la fenêtre : RedTime s'arrête.</summary>
    Quit = 3,

    /// <summary>Vers la fenêtre : une session vient de changer dans la base.</summary>
    DataChanged = 4,

    /// <summary>Vers l'agent : l'utilisateur a changé un réglage ou classé une app.</summary>
    ConfigChanged = 5,

    /// <summary>Vers l'agent : fermer la fenêtre, remettre la copie choisie dans les réglages, puis repartir.</summary>
    Restore = 6,
}
