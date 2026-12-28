namespace RedTime.App.Pages;

/// <summary>Une entrée du menu. <paramref name="Icon"/> est un caractère de Segoe Fluent Icons.</summary>
public abstract record Page(string Name, string Icon);

public sealed record HomePage(HomeViewModel Model) : Page(Strings.NavHome, "\uE80F");

/// <summary>Page dont l'écran n'est pas encore construit.</summary>
public sealed record UpcomingPage(string Name, string Icon, string Title, string Text) : Page(Name, Icon);

public sealed record SettingsPage(string DataFolder, string Version) : Page(Strings.NavSettings, "\uE713");
