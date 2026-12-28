namespace RedTime.App.Pages;

/// <summary>Une entrée du menu. <paramref name="Icon"/> est un caractère de Segoe Fluent Icons.</summary>
public abstract record Page(string Name, string Icon)
{
    /// <summary>Pour la seule page qui montre un nombre dans le menu.</summary>
    public virtual InboxViewModel? Inbox => null;
}

public sealed record HomePage(HomeViewModel Model) : Page(Strings.NavHome, "\uE80F");

/// <summary>Page dont l'écran n'est pas encore construit.</summary>
public sealed record UpcomingPage(string Name, string Icon, string Title, string Text) : Page(Name, Icon);

public sealed record InboxPage(InboxViewModel Model) : Page(Strings.NavInbox, "\uE7B8")
{
    public override InboxViewModel Inbox => Model;
}

public sealed record SettingsPage(SettingsViewModel Model) : Page(Strings.NavSettings, "\uE713");
