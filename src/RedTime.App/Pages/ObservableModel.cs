using System.ComponentModel;

namespace RedTime.App.Pages;

/// <summary>Prévient l'écran que tout a pu changer. Les pages sont petites : le détail ne ferait rien gagner.</summary>
public abstract class ObservableModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
