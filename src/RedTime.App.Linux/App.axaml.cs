using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace RedTime.App;

public sealed partial class App : Application
{
    /// <summary>Appelé une fois l'interface prête.</summary>
    public Action<IClassicDesktopStyleApplicationLifetime>? Started { get; init; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Started?.Invoke(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
