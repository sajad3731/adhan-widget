using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Adhan.App.Views;

/// <summary>Small builders so views built in code share the theme-aware styles of App.xaml.</summary>
internal static class Ui
{
    public static Style Style(string key) => (Style)Application.Current.Resources[key];

    public static TextBlock Text(string value, string? style = null) => new()
    {
        Text = value,
        Style = style is null ? null : Style(style),
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static StackPanel Stack(double spacing, params UIElement[] children)
    {
        var panel = new StackPanel { Spacing = spacing };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    public static StackPanel Row(double spacing, params UIElement[] children)
    {
        var panel = Stack(spacing, children);
        panel.Orientation = Orientation.Horizontal;
        return panel;
    }

    public static Border Card(UIElement content, string style = "Card") =>
        new() { Style = Style(style), Child = content };

    /// <summary>A label at the start and a value at the end of one line.</summary>
    public static Grid Pair(UIElement start, UIElement end)
    {
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn((FrameworkElement)end, 1);
        grid.Children.Add(start);
        grid.Children.Add(end);
        return grid;
    }
}
