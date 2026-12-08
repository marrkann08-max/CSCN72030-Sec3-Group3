using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Watershield.Core.History;

namespace Watershield.App.History;

public sealed class HistoryViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private readonly HistoryService service;
    private HistoryFilter? applied;
    private int offset;

    public ObservableCollection<EventRecord> Rows { get; } =
        new();

    public bool HasNext { get; private set; }
    public bool HasPrevious => offset > 0;

    public string Message { get; private set; } =
        "Choose filters and search.";

    public HistoryViewModel(HistoryService service) =>
        this.service = service;

    public async Task SearchAsync(HistoryFilter filter)
    {
        var (snapshot, rows) = await service.BeginSearchAsync(filter, 101);
        applied = snapshot;
        offset = 0;
        Apply(rows);
    }

    public async Task MoveAsync(int direction)
    {
        if (applied is null
            || (direction > 0 && !HasNext)
            || (direction < 0 && !HasPrevious))
            return;

        int next = Math.Max(
            0, offset + Math.Sign(direction) * 100);

        var rows = await service.SearchAsync(
            applied, next, 101);

        offset = next;
        Apply(rows);
    }

    public async Task ExportAsync(string path)
    {
        if (applied is null)
            throw new InvalidOperationException(
                "Search first to choose the export filters.");

        Message =
            $"Exported {await service.ExportAsync(path, applied)} "
            + "matching records.";

        Changed(nameof(Message));
    }

    public void ReportError(string message)
    {
        Message = message;
        Changed(nameof(Message));
    }

    private void Apply(IReadOnlyList<EventRecord> rows)
    {
        Rows.Clear();

        foreach (var row in rows.Take(100))
            Rows.Add(row);

        HasNext = rows.Count > 100;

        Message = Rows.Count == 0
            ? "No records found."
            : $"Page {offset / 100 + 1}. Filters use UTC. "
                + "Export includes every matching row.";

        Changed(nameof(Message));
        Changed(nameof(HasNext));
        Changed(nameof(HasPrevious));
    }
}
