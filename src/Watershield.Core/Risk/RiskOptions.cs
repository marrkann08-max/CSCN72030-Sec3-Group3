using System.Text.Json;

namespace Watershield.Core.Risk;

public sealed record RiskOptions
{
    public double FrictionWeight { get; init; } = 50;
    public double SnowWeight { get; init; } = 30;
    public double SnowSaturationCm { get; init; } = 15;
    public double IceWeight { get; init; } = 35;
    public double FreezingTemperatureC { get; init; } = 0;
    public double IceHumidityPercent { get; init; } = 80;
    public int ElevatedMinimum { get; init; } = 40;
    public int HighMinimum { get; init; } = 60;
    public int CriticalMinimum { get; init; } = 80;

    public static RiskOptions Load(string path)
    {
        var options = JsonSerializer.Deserialize<RiskOptions>(File.ReadAllText(path),
            new JsonSerializerOptions { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow })
            ?? throw new InvalidDataException("Risk configuration must be a JSON object.");
        options.Validate();
        return options;
    }

    public void Validate()
    {
        double[] weights = [FrictionWeight, SnowWeight, IceWeight];
        if (weights.Any(value => !double.IsFinite(value) || value < 0 || value > 100)
            || !double.IsFinite(SnowSaturationCm) || SnowSaturationCm <= 0
            || !double.IsFinite(FreezingTemperatureC)
            || !double.IsFinite(IceHumidityPercent) || IceHumidityPercent is < 0 or > 100
            || ElevatedMinimum < 1 || ElevatedMinimum >= HighMinimum
            || HighMinimum >= CriticalMinimum || CriticalMinimum > 100)
        {
            throw new ArgumentException("Risk weights, thresholds and level boundaries must be valid and ordered.");
        }
    }
}
