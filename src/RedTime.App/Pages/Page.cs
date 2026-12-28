using System.Windows;

namespace RedTime.App.Pages;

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

    /// <summary>La page n'est plus à l'écran, ou la fenêtre est réduite.</summary>
    public virtual void Pause()
    {
    }

    public override string ToString() => Name;

    protected abstract FrameworkElement CreateView();
}
