using Avalonia.Automation;
using Avalonia.Controls;
using RedTime.App.Pages;

namespace RedTime.App.Controls;

/// <summary>« Ignorer », sur chaque ligne ou carte qui montre une app.</summary>
public sealed class IgnoreButton : Button
{
    public IgnoreButton()
    {
        Content = Strings.Ignore;
        ToolTip.SetTip(this, Strings.IgnoreTip);
        Classes.Add("SmallButton");
        DataContextChanged += (_, _) => AutomationProperties.SetName(
            this, DataContext is IAppItem { Name: { } name } ? $"{Strings.Ignore}, {name}" : Strings.Ignore);
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnClick()
    {
        // Sans « base.OnClick() » : la ligne autour est aussi un bouton, et ouvrirait la fiche de l'app.
        if (DataContext is IAppItem { AppId: { } id } && TopLevel.GetTopLevel(this) is MainWindow window)
        {
            window.Ignore(id);
        }
    }
}
