using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Watershield.Core.Risk;

namespace Watershield.App.Mapping;

// risk colours from Prisha's style guide (critical / high / unavailable), plus green and amber
// for the two lower levels. Always shown next to a text label, never colour on its own.
public static class RiskColours
{
    public static readonly SolidColorBrush Normal = Freeze("#1F7A4D");
    public static readonly SolidColorBrush Elevated = Freeze("#B7791F");
    public static readonly SolidColorBrush High = Freeze("#8A4B00");
    public static readonly SolidColorBrush Critical = Freeze("#B42318");
    public static readonly SolidColorBrush Unavailable = Freeze("#596579");

    public static SolidColorBrush For(RiskLevel? level) => level switch
    {
        RiskLevel.Normal => Normal,
        RiskLevel.Elevated => Elevated,
        RiskLevel.High => High,
        RiskLevel.Critical => Critical,
        _ => Unavailable,
    };

    public static SolidColorBrush Tint(RiskLevel? level)
    {
        var colour = For(level).Color;
        return Freeze(Color.FromArgb(28, colour.R, colour.G, colour.B));
    }

    public static SolidColorBrush ForVehicle(string status) => status.ToUpperInvariant() switch
    {
        "AVAILABLE" => Normal,
        "DISPATCHED" or "EN_ROUTE" or "WORKING" => Freeze("#1D5FA8"),
        _ => Unavailable,
    };

    public static SolidColorBrush Freeze(string hex) => Freeze((Color)ColorConverter.ConvertFromString(hex));

    private static SolidColorBrush Freeze(Color colour)
    {
        var brush = new SolidColorBrush(colour);
        brush.Freeze();
        return brush;
    }
}

// lets the road list template colour its dot/chip from a RiskLevel? (Tint for the chip background)
public sealed class RiskBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        parameter as string == "tint" ? RiskColours.Tint(value as RiskLevel?) : RiskColours.For(value as RiskLevel?);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
