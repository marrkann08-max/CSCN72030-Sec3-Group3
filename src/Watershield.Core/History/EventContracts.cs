namespace Watershield.Core.History;

public sealed record EventRecord(
    string Id, DateTimeOffset TimestampUtc, string Source,
    string Type, string Severity, string User,
    string Message, string Payload);

public sealed record HistoryFilter(
    DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    string? Source = null, string? Severity = null,
    string? Type = null)
{
    internal long? InsertionWatermark { get; init; }
}

public sealed record StoredUser(
    string Username, string PasswordHash, string Role);

public interface IEventRepository
{
    void Initialize();
    void Append(EventRecord item);
    HistoryFilter CaptureHistorySnapshot(HistoryFilter filter);
    IReadOnlyList<EventRecord> Query(
        HistoryFilter filter, int offset, int limit);
    void Visit(HistoryFilter filter, Action<EventRecord> read);
    StoredUser? FindUser(string username);
    bool HasUsers();
    bool TryBootstrap(StoredUser administrator);
    void AddUser(StoredUser user);
}
