using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using RedTime.App.Pages;

namespace RedTime.App.Controls;

/// <summary>« Ignorer », sur chaque ligne ou carte qui montre une app.</summary>
public sealed class IgnoreButton : Button
{
    public IgnoreButton()
    {
        Content = Strings.Ignore;
        ToolTip = Strings.IgnoreTip;
        SetResourceReference(StyleProperty, "SmallButton");
        DataContextChanged += (_, _) => AutomationProperties.SetName(
            this, DataContext is IAppItem { Name: { } name } ? $"{Strings.Ignore}, {name}" : Strings.Ignore);
    }

    protected override void OnClick()
    {
        // Sans « base.OnClick() » : la ligne autour est aussi un bouton, et ouvrirait la fiche de l'app.
        if (DataContext is IAppItem { AppId: { } id } && Window.GetWindow(this) is MainWindow window)
        {
            window.Ignore(id);
        }
    }
}
