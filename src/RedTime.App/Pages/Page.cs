using System.Windows;

namespace RedTime.App.Pages;

/// <summary>Une ligne ou une carte qui montre une app : K et L agissent sur elle quand on la pointe.</summary>
public interface IAppItem
{
    long? AppId { get; }
}

/// <summary>Une page et ce qu'elle montre. Son écran est gardé : revenir en arrière retrouve sa place.</summary>
public abstract class Page(AppServices services) : ObservableModel
{
    private FrameworkElement? _view;

    public abstract string Name { get; }

    /// <summary>Caractère de Segoe Fluent Icons, pour une page du menu.</summary>
    public virtual string Icon => string.Empty;

    /// <summary>Nombre affiché dans le menu.</summary>
    public virtual int Badge => 0;

    public bool HasBadge => Badge > 0;

    public FrameworkElement View => _view ??= CreateView();

    protected AppServices Services { get; } = services;

    /// <summary>Relit la base. Appelé quand la page s'affiche et à chaque changement pendant qu'on la regarde.</summary>
    public abstract void Refresh();

    /// <summary>Touche K, quand aucune app n'est pointée ailleurs.</summary>
    /// <returns>Faux si la page ne sait pas de quelle app il s'agit.</returns>
    public virtual bool Keep() => false;

    /// <summary>Touche L, de la même façon.</summary>
    public virtual bool Loose() => false;

    /// <summary>La page n'est plus à l'écran, ou la fenêtre est réduite.</summary>
    public virtual void Pause()
    {
    }

    public override string ToString() => Name;

    protected abstract FrameworkElement CreateView();
}
