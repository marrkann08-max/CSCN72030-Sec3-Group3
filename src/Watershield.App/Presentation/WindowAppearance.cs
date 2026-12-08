using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Watershield.App.Presentation;

/// <summary>Shared presentation only; account and command permissions stay in their existing services.</summary>
public static class WindowAppearance
{
    public static void Apply(Window window)
    {
        window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Watershield.App;component/Mapping/MapTheme.xaml", UriKind.Relative) });
        window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Watershield.App;component/Presentation/InterfaceTheme.xaml", UriKind.Relative) });
        window.Background = Brush("#F3F6FA"); window.Foreground = Brush("#142C44");
        window.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); window.FontSize = 14;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
    }

    public static SolidColorBrush Brush(string colour) => new((Color)ColorConverter.ConvertFromString(colour));
    public static TextBlock Heading(string text, double size = 22) => new() { Text = text, FontSize = size,
        FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
    public static Border Card(UIElement content, Thickness? padding = null) => new() { Child = content,
        Background = Brushes.White, BorderBrush = Brush("#DCE5EE"), BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10), Padding = padding ?? new Thickness(20) };
}
