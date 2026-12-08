namespace Watershield.Core.History;

/// <summary>A persisted event with a unique ID, UTC occurrence time, source and acting user.</summary>
public sealed record EventRecord(
    string Id, DateTimeOffset TimestampUtc, string Source,
    string Type, string Severity, string User,
    string Message, string Payload);

/// <summary>An inclusive time range with optional exact source, severity and type matches.</summary>
public sealed record HistoryFilter(
    DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    string? Source = null, string? Severity = null,
    string? Type = null)
{
    internal long? InsertionWatermark { get; init; }
}

public sealed record StoredUser(
    string Username, string PasswordHash, string Role, bool Enabled = true);

/// <summary>Defines storage for append-only event history and local accounts.</summary>
public interface IEventRepository
{
    void Initialize();
    void Append(EventRecord item);
    /// <summary>Saves several events. A retried batch must not duplicate events already saved.</summary>
    void AppendBatch(IReadOnlyList<EventRecord> items)
    {
        foreach (EventRecord item in items) Append(item);
    }
    /// <summary>Limits a search to the events committed when the snapshot is captured.</summary>
    HistoryFilter CaptureHistorySnapshot(HistoryFilter filter);
    IReadOnlyList<EventRecord> Query(
        HistoryFilter filter, int offset, int limit);
    void Visit(HistoryFilter filter, Action<EventRecord> read);
    StoredUser? FindUser(string username);
    bool HasUsers();
    bool TryBootstrap(StoredUser administrator);
    void AddUser(StoredUser user);
    void UpdateUser(string actor, string username, string role, bool enabled) => throw new NotSupportedException("Account updates are not supported.");
}
