namespace Watershield.Core.Risk;

public sealed record RiskInputs(double RoadTemperature, double SurfaceTemperature,
    double SnowDepth, double Humidity, double Friction, string RoadCondition);

public interface IRiskRule
{
    double Calculate(RiskInputs inputs, RiskOptions options);
}

public sealed class FrictionRule : IRiskRule
{
    public double Calculate(RiskInputs inputs, RiskOptions options) =>
        options.FrictionWeight * (1 - inputs.Friction);
}

public sealed class SnowAccumulationRule : IRiskRule
{
    public double Calculate(RiskInputs inputs, RiskOptions options) =>
        options.SnowWeight * Math.Min(inputs.SnowDepth / options.SnowSaturationCm, 1);
}

public sealed class IceFormationRule : IRiskRule
{
    public double Calculate(RiskInputs inputs, RiskOptions options)
    {
        bool freezing = inputs.SurfaceTemperature <= options.FreezingTemperatureC;
        bool moisture = inputs.RoadTemperature <= options.FreezingTemperatureC
            || inputs.Humidity >= options.IceHumidityPercent;
        bool icySurface = inputs.RoadCondition is "WET" or "SNOW" or "ICE";
        return freezing && moisture && icySurface ? options.IceWeight : 0;
    }
}
