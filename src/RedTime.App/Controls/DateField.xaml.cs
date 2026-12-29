using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RedTime.Core.Statistics;

namespace RedTime.App.Controls;

/// <summary>Une date, choisie dans un petit calendrier. Aucune date future : rien n'y est encore enregistré.</summary>
public partial class DateField : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(DateOnly),
        typeof(DateField),
        new FrameworkPropertyMetadata(DateOnly.MinValue, (d, _) => ((DateField)d).ShowValue()));

    private const int Cells = 42;

    private DateOnly _month;

    public DateField()
    {
        InitializeComponent();
        for (var i = 0; i < Cells; i++)
        {
            var day = new Button { Style = (Style)FindResource("DayButton") };
            day.Click += OnDay;
            Days.Children.Add(day);
        }

        for (var i = 0; i < 7; i++)
        {
            Weekdays.Children.Add(new TextBlock
            {
                FontSize = 12,
                Foreground = (Brush)FindResource("TextSoft"),
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 4, 0, 4),
            });
        }
    }

    public DateOnly Value
    {
        get => (DateOnly)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    private void ShowValue()
    {
        var name = AutomationProperties.GetName(this);
        Text.Text = Value.ToString(Core.Language.IsFrench ? "d MMM yyyy" : "MMM d, yyyy", Format.Culture);
        AutomationProperties.SetName(Field, $"{name} {Value.ToString("D", Format.Culture)}");
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        _month = new DateOnly(Value.Year, Value.Month, 1);
        ShowMonth();
        Calendar.IsOpen = true;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        // Cliquer de nouveau sur le champ ferme le calendrier, au lieu de le fermer puis de le rouvrir.
        Field.IsHitTestVisible = false;
        Days.Children.OfType<Button>().First(b => Value.Equals(b.Tag)).Focus();
    }

    private void OnClosed(object? sender, EventArgs e) => Field.IsHitTestVisible = true;

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void OnMove(object sender, RoutedEventArgs e)
    {
        _month = _month.AddMonths(int.Parse((string)((Button)sender).Tag, CultureInfo.InvariantCulture));
        ShowMonth();
    }

    private void OnDay(object sender, RoutedEventArgs e)
    {
        Close();
        SetCurrentValue(ValueProperty, (DateOnly)((Button)sender).Tag);
        GetBindingExpression(ValueProperty)?.UpdateSource();
    }

    private void Close()
    {
        Calendar.IsOpen = false;
        Field.Focus();
    }

    private void ShowMonth()
    {
        var today = Format.Today;
        if (_month > today)
        {
            _month = new DateOnly(today.Year, today.Month, 1);
        }

        Month.Text = Format.Capital(_month.ToString("MMMM yyyy", Format.Culture));
        NextMonth.IsEnabled = _month.AddMonths(1) <= today;
        NextYear.IsEnabled = NextMonth.IsEnabled;

        var day = Period.WeekOf(_month, Format.WeekStart);
        for (var i = 0; i < 7; i++)
        {
            ((TextBlock)Weekdays.Children[i]).Text = day.AddDays(i).ToString("ddd", Format.Culture)[..2];
        }

        foreach (Button cell in Days.Children)
        {
            cell.Tag = day;
            cell.Content = day.Day.ToString(CultureInfo.InvariantCulture);
            cell.IsEnabled = day <= today;
            cell.Background = (Brush)FindResource(day == Value ? "Red" : "Surface");
            cell.BorderBrush = (Brush)FindResource(day == today ? "RedMark" : "Surface");
            cell.Foreground = (Brush)FindResource(day.Month == _month.Month ? "Text" : "TextSoft");
            AutomationProperties.SetName(cell, day.ToString("D", Format.Culture));
            day = day.AddDays(1);
        }
    }
}
