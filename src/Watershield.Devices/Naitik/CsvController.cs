using Watershield.Core.Contracts;

namespace Watershield.Devices.Naitik;

/// <summary>Runs a simulated actuator from looping CSV telemetry with an in-memory command override.</summary>
/// <typeparam name="TState">The validated state published by the actuator.</typeparam>
public abstract class CsvController<TState> : IActuator where TState : class
{
    private readonly string csvPath;
    private readonly TimeProvider clock;
    private LoopedCsvDataSource? source;
    private TState? currentState;
    private TState? commandedState;

    protected CsvController(
        string deviceId, string csvPath, TimeProvider? clock)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(csvPath);

        DeviceId = deviceId;
        this.csvPath = csvPath;
        this.clock = clock ?? TimeProvider.System;
    }

    public string DeviceId { get; }
    public abstract string Name { get; }
    public DeviceStatus Status { get; private set; } = DeviceStatus.Offline;

    public event Action<DeviceEvent>? EventRaised;

    protected abstract string[] Columns { get; }
    protected abstract TState? ParseRow(string[] fields);
    protected abstract IReadOnlyDictionary<string, TelemetryValue> GetValues(TState state);
    protected abstract string GetSegment(TState state);
    protected abstract string Describe(TState state);

    protected abstract TState? ApplyCommand(
        ControlCommand command, TState current, out string message);

    protected virtual bool ReturnCompleted(TState commanded, TState baseline) => false;

    /// <summary>Loads the scenario CSV and resets previous readings and accepted commands.</summary>
    public void Initialize()
    {
        source = null;
        currentState = null;
        commandedState = null;

        try
        {
            source = new LoopedCsvDataSource(csvPath, Columns);
            Status = DeviceStatus.Online;
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Status = DeviceStatus.Fault;
            Report($"Cannot load simulation data: {ex.Message}");
        }
    }

    /// <summary>Reads the next valid scenario row and publishes the effective controller state.</summary>
    public TelemetryPacket ReadTelemetry()
    {
        if (source is null)
        {
            throw new InvalidOperationException(
                "Initialize a valid simulation file before polling.");
        }

        for (int row = 0; row < source.Count; row++)
        {
            var baseline = ParseRow(source.Next());

            if (baseline is null)
            {
                Report("Skipped an invalid simulation row.");
                continue;
            }

            if (commandedState is { } commanded && ReturnCompleted(commanded, baseline))
            {
                commandedState = baseline;
            }

            currentState = commandedState ?? baseline;
            Status = DeviceStatus.Online;

            return new TelemetryPacket(
                DeviceId, GetType().Name, GetSegment(currentState), clock.GetUtcNow(),
                GetValues(currentState), TelemetryQuality.Ok);
        }

        Status = DeviceStatus.Fault;

        return new TelemetryPacket(
            DeviceId, GetType().Name, "", clock.GetUtcNow(),
            new Dictionary<string, TelemetryValue>(), TelemetryQuality.Fault);
    }

    /// <summary>Validates a command envelope and applies it to the last effective state once polled.</summary>
    /// <remarks>Application services handle permission checks and user confirmation before calling this method.</remarks>
    public CommandResult Execute(ControlCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.TargetDeviceId != DeviceId)
        {
            return Reject(command, "Command targets another device.");
        }

        if (command.CommandId == Guid.Empty || string.IsNullOrWhiteSpace(command.IssuedBy))
        {
            return Reject(command, "A command ID and issuing user are required.");
        }

        if (Status != DeviceStatus.Online || currentState is not { } current)
        {
            return Reject(command, "Poll an online controller before sending commands.");
        }

        var next = ApplyCommand(command, current, out string message);

        if (next is null)
        {
            return Reject(command, message);
        }

        currentState = next;
        commandedState = next;
        Report(message);

        return new CommandResult(
            command.CommandId, CommandOutcome.Success, Describe(next), message);
    }

    /// <summary>Rewinds the loaded CSV and discards the command override.</summary>
    public void ResetScenario()
    {
        if (source is null)
        {
            throw new InvalidOperationException("Initialize before resetting the scenario.");
        }

        source.Reset();
        currentState = null;
        commandedState = null;
        Status = DeviceStatus.Online;
    }

    /// <summary>Discards playback and command state and marks the actuator offline.</summary>
    public void Shutdown()
    {
        source = null;
        currentState = null;
        commandedState = null;
        Status = DeviceStatus.Offline;
    }

    private CommandResult Reject(ControlCommand command, string reason)
    {
        Report(reason);
        string state = currentState is { } current ? Describe(current) : "";

        return new CommandResult(
            command.CommandId, CommandOutcome.Rejected, state, reason);
    }

    private void Report(string message)
    {
        EventRaised?.Invoke(new DeviceEvent(DeviceId, clock.GetUtcNow(), message));
    }
}

