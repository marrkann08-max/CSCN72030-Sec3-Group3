using Watershield.Core.Contracts;

namespace Watershield.Devices.Keshav;

/// <summary>The two positions supported by the simulated snowplow blade.</summary>
public enum BladePosition
{
    /// <summary>The blade is raised.</summary>
    Up,
    /// <summary>The blade is lowered.</summary>
    Down
}

/// <summary>Replays blade feedback and preserves accepted position commands until the scenario is reset.</summary>
/// <remarks>Physical actuation, user authorization, confirmation and audit logging belong to the application control layer.</remarks>
public sealed class SnowplowBladeController : IActuator
{

    private readonly string? scenarioPath;

    /// <summary>Creates a helper for direct scenario operations; initialization requires a configured scenario path.</summary>
    public SnowplowBladeController() { }

    /// <summary>Creates a simulated blade controller for one device, road segment and CSV file.</summary>
    /// <param name="deviceId">Nonblank controller identifier used to validate command targets.</param>
    /// <param name="segmentId">Nonblank road segment identifier attached to telemetry.</param>
    /// <param name="csvPath">CSV file with a blade_state header and UP/DOWN data rows.</param>
    /// <exception cref="ArgumentException">An identifier or path is blank.</exception>
    public SnowplowBladeController(string deviceId, string segmentId, string csvPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(segmentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(csvPath);

        DeviceId = deviceId;
        SegmentId = segmentId;
        scenarioPath = csvPath;
    }

    /// <summary>Gets the command target and telemetry device identifier.</summary>
    public string DeviceId { get; } = "blade";
    /// <summary>Gets the associated road segment identifier.</summary>
    public string SegmentId { get; } = "";
    /// <summary>Gets the display name.</summary>
    public string Name => "Snowplow blade controller";
    /// <summary>Gets the lifecycle status used to gate shared-contract commands.</summary>
    public DeviceStatus Status { get; private set; } = DeviceStatus.Offline;

    /// <summary>Reports initialization failures with UTC timestamps.</summary>
    public event Action<DeviceEvent>? EventRaised;

    /// <summary>Loads the configured scenario and marks the controller Online; handled file/data errors mark it Fault.</summary>
    public void Initialize()
    {
        if (scenarioPath is null)
        {
            ReportFault("A scenario path is required.");
            return;
        }

        try
        {
            LoadScenario(scenarioPath!);
            Status = DeviceStatus.Online;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ReportFault(exception.Message);
        }
    }

    /// <summary>Marks the controller Offline so Execute rejects commands.</summary>
    public void Shutdown() => Status = DeviceStatus.Offline;

    /// <summary>Returns blade_state as UP/DOWN with no unit, or an empty Fault-quality packet when not Online.</summary>
    public TelemetryPacket ReadTelemetry()
    {
        var values = new Dictionary<string, TelemetryValue>();
        bool online = Status == DeviceStatus.Online;
        if (online)
        {
            values["blade_state"] = new(PollFeedback().ToString().ToUpperInvariant(), "");
        }

        return new TelemetryPacket(
            DeviceId, nameof(SnowplowBladeController), SegmentId, DateTimeOffset.UtcNow, values,
            online ? TelemetryQuality.Ok : TelemetryQuality.Fault);
    }

    private void ReportFault(string message)
    {
        Status = DeviceStatus.Fault;
        EventRaised?.Invoke(new DeviceEvent(DeviceId, DateTimeOffset.UtcNow, message));
    }

    /// <summary>Validates and executes an online SetBlade command with an exact UP or DOWN parameter.</summary>
    /// <param name="command">A command for this device with a nonempty command ID and nonblank issuer.</param>
    /// <returns>Success with the accepted position, or Rejected with the preserved current position.</returns>
    /// <remarks>This checks command structure and lifecycle status, not the issuer's role. The application must authorize and confirm first.</remarks>
    /// <exception cref="ArgumentNullException">The command is null.</exception>
    public CommandResult Execute(ControlCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (Status != DeviceStatus.Online ||
            command.TargetDeviceId != DeviceId ||
            command.CommandId == Guid.Empty ||
            string.IsNullOrWhiteSpace(command.IssuedBy) ||
            command.Action != "SetBlade" ||
            !TrySetPosition(command.Parameter))
        {
            return new CommandResult(
                command.CommandId, CommandOutcome.Rejected,
                Position.ToString().ToUpperInvariant(), "Expected an online blade and a valid SetBlade command.");
        }

        return new CommandResult(
            command.CommandId, CommandOutcome.Success,
            Position.ToString().ToUpperInvariant(), "Blade position updated.");
    }

    private BladePosition[] scenarioReadings = [];
    private int nextReadingIndex;
    private BladePosition? commandedPosition;

    /// <summary>Gets the last reported or commanded position; defaults to Up before a scenario is loaded.</summary>
    public BladePosition Position { get; private set; } = BladePosition.Up;

    /// <summary>Loads valid UP/DOWN rows and resets playback and any prior command override.</summary>
    /// <param name="csvPath">CSV file with an exact blade_state header after trimming whitespace.</param>
    /// <remarks>Invalid rows are skipped. Loading directly does not mark the device Online; use Initialize for the shared lifecycle.</remarks>
    /// <exception cref="InvalidDataException">The header is invalid or no valid position rows remain.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public void LoadScenario(string csvPath)
    {
        using var rows = File.ReadLines(csvPath).GetEnumerator();

        if (!rows.MoveNext() || rows.Current.Trim() != "blade_state")
        {
            throw new InvalidDataException("Expected a blade_state CSV header.");
        }

        var validReadings = new List<BladePosition>();

        while (rows.MoveNext())
        {
            if (ParsePosition(rows.Current.Trim()) is { } position)
            {
                validReadings.Add(position);
            }
        }

        if (validReadings.Count == 0)
        {
            throw new InvalidDataException("The blade CSV contains no usable readings.");
        }

        scenarioReadings = validReadings.ToArray();
        ResetScenario();
    }

    /// <summary>Advances the looping CSV baseline and returns the command override when one exists.</summary>
    /// <exception cref="InvalidOperationException">No scenario has been loaded.</exception>
    public BladePosition PollFeedback()
    {
        EnsureScenarioLoaded();

        Position = commandedPosition ?? scenarioReadings[nextReadingIndex];
        nextReadingIndex = (nextReadingIndex + 1) % scenarioReadings.Length;
        return Position;
    }

    /// <summary>Clears the command override and restores the first baseline position without changing lifecycle status.</summary>
    /// <exception cref="InvalidOperationException">No scenario has been loaded.</exception>
    public void ResetScenario()
    {
        EnsureScenarioLoaded();

        nextReadingIndex = 0;
        commandedPosition = null;
        Position = scenarioReadings[0];
    }

    /// <summary>Accepts exact UP/DOWN text and preserves that position across later feedback polls.</summary>
    /// <returns>True for a valid position; false leaves state unchanged.</returns>
    /// <remarks>This low-level helper bypasses lifecycle, target and authorization checks. Application commands must use Execute through the control layer.</remarks>
    public bool TrySetPosition(string? command)
    {
        if (ParsePosition(command) is not { } position)
        {
            return false;
        }

        Position = position;
        commandedPosition = position;
        return true;
    }

    private void EnsureScenarioLoaded()
    {
        if (scenarioReadings.Length == 0)
        {
            throw new InvalidOperationException("Load a blade scenario before polling or resetting it.");
        }
    }

    private static BladePosition? ParsePosition(string? value) => value switch
    {
        "UP" => BladePosition.Up,
        "DOWN" => BladePosition.Down,
        _ => null
    };
}
