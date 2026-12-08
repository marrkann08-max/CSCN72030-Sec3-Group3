using System.Text.Json;
using Watershield.Core.Risk;

namespace Watershield.Core.Settings;

/// <summary>Persisted runtime settings for polling and road-risk level boundaries.</summary>
public sealed record SystemSettings(int PollingIntervalSeconds, RiskOptions Risk)
{
    public int ResponseWindowSeconds { get; init; } = 120;

    /// <summary>Validates the polling interval and all risk-engine options.</summary>
    public void Validate()
    {
        if (PollingIntervalSeconds is < 1 or > 60)
            throw new ArgumentOutOfRangeException(nameof(PollingIntervalSeconds), "Polling interval must be between 1 and 60 seconds.");
        if (ResponseWindowSeconds is < 10 or > 3600) throw new ArgumentOutOfRangeException(nameof(ResponseWindowSeconds), "Response observation period must be 10 to 3600 seconds.");
        ArgumentNullException.ThrowIfNull(Risk);
        Risk.Validate();
    }
}

/// <summary>Loads, validates, authorizes, persists, and audits system settings.</summary>
public sealed class SystemSettingsService
{
    private readonly object gate = new();
    private readonly string path;
    private readonly Func<string, bool> isAdministrator;
    private readonly Func<string, string, string, string, bool> audit;
    private SystemSettings? current;

    /// <summary>Creates a settings service backed by a JSON file and administrator/audit callbacks.</summary>
    public SystemSettingsService(string path, Func<string, bool> isAdministrator,
        Func<string, string, string, string, bool> audit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        this.path = path;
        this.isAdministrator = isAdministrator ?? throw new ArgumentNullException(nameof(isAdministrator));
        this.audit = audit ?? throw new ArgumentNullException(nameof(audit));
    }

    public string? LoadWarning { get; private set; }

    /// <summary>Returns the persisted configuration, or validated defaults when no file exists.</summary>
    public SystemSettings Load(RiskOptions? defaults = null)
    {
        lock (gate)
        {
            if (current is not null) return current;
            var fallback = new SystemSettings(2, defaults ?? new RiskOptions());
            fallback.Validate();
            try
            {
                var candidate = File.Exists(path)
                    ? JsonSerializer.Deserialize<SystemSettings>(File.ReadAllText(path))
                        ?? throw new InvalidDataException("Settings file must contain a JSON object.")
                    : fallback;
                candidate.Validate();
                current = candidate;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
            {
                LoadWarning = "Saved settings could not be loaded. Validated defaults are active; an Administrator can review and save settings. " + error.Message;
                current = fallback; // Preserve the original file until an explicit authorized save.
            }
            return current;
        }
    }

    /// <summary>Validates and saves a complete settings change; unauthorized or invalid changes leave the prior settings intact.</summary>
    public bool TrySave(string username, SystemSettings replacement, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(username) || !isAdministrator(username))
        {
            error = "Administrator access is required to save settings.";
            return false;
        }
        try { replacement.Validate(); }
        catch (ArgumentException exception) { error = exception.Message; return false; }
        catch (InvalidOperationException exception) { error = exception.Message; return false; }

        lock (gate)
        {
            SystemSettings previous;
            try { previous = current ?? Load(); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
            { error = "Current settings could not be loaded: " + exception.Message; return false; }

            try
            {
                string fullPath = Path.GetFullPath(path);
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                string temporary = fullPath + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(replacement, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temporary, fullPath, overwrite: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            { error = "Settings could not be saved: " + exception.Message; return false; }

            current = replacement;
            LoadWarning = null;
            AuditIfChanged(username, "ResponseWindowSeconds", previous.ResponseWindowSeconds, replacement.ResponseWindowSeconds);
            AuditIfChanged(username, "PollingIntervalSeconds", previous.PollingIntervalSeconds, replacement.PollingIntervalSeconds);
            AuditIfChanged(username, "ElevatedMinimum", previous.Risk.ElevatedMinimum, replacement.Risk.ElevatedMinimum);
            AuditIfChanged(username, "HighMinimum", previous.Risk.HighMinimum, replacement.Risk.HighMinimum);
            AuditIfChanged(username, "CriticalMinimum", previous.Risk.CriticalMinimum, replacement.Risk.CriticalMinimum);
            error = "Settings saved.";
            return true;
        }
    }

    private void AuditIfChanged<T>(string username, string name, T oldValue, T newValue)
    {
        if (!EqualityComparer<T>.Default.Equals(oldValue, newValue))
            audit(username, name, Convert.ToString(oldValue, System.Globalization.CultureInfo.InvariantCulture)!,
                Convert.ToString(newValue, System.Globalization.CultureInfo.InvariantCulture)!);
    }
}
