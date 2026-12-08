using System.Text.Json;
using System.Threading.Channels;
using System.Data.Common;

namespace Watershield.Core.History;

/// <summary>Queues event records and persists them on a background worker.</summary>
/// <remarks>The bounded queue is in memory. Retriable database or I/O failures delay writes and report status.</remarks>
public sealed class EventLogger : IAsyncDisposable
{
    private readonly IEventRepository repository;

    private readonly Channel<EventRecord> queue =
        Channel.CreateBounded<EventRecord>(10000);

    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private int pending;

    /// <summary>Gets the number of accepted events still waiting to be saved.</summary>
    public int Pending => Volatile.Read(ref pending);

    /// <summary>Gets the most recent warning or recovery message.</summary>
    public string Status { get; private set; } = "";

    /// <summary>Reports queue or storage status. UI subscribers must marshal to their dispatcher.</summary>
    public event Action<string>? StatusChanged;

    /// <summary>Starts the worker, which initializes the repository before writing queued events.</summary>
    public EventLogger(IEventRepository repository)
    {
        this.repository = repository;
        worker = Task.Run(WriteLoop);
    }

    /// <summary>Serializes and queues an event without waiting for SQLite. Returns false if the queue cannot accept it.</summary>
    /// <remarks>Use the producer's occurrence time when available. Otherwise, the logger captures the current UTC time.</remarks>
    public bool Log(
        string source, string type, string severity,
        string user, string message, object? payload = null,
        DateTimeOffset? occurredAt = null)
    {
        var item = new EventRecord(
            Guid.NewGuid().ToString("N"),
            occurredAt?.ToUniversalTime() ?? DateTimeOffset.UtcNow,
            source, type, severity, user, message,
            JsonSerializer.Serialize(payload));

        Interlocked.Increment(ref pending);

        if (queue.Writer.TryWrite(item))
            return true;

        Interlocked.Decrement(ref pending);

        ReportStatus(
            "Logging queue is full or closed. "
            + "This event was not accepted.");

        return false;
    }

    private async Task Retry(Action operation)
    {
        bool warned = false;

        while (true)
        {
            stop.Token.ThrowIfCancellationRequested();

            try
            {
                operation();

                if (warned)
                    ReportStatus(
                        "Database connection restored.");

                return;
            }
            catch (Exception exception)
                when (exception is DbException
                    or IOException
                    or UnauthorizedAccessException)
            {
                if (!warned)
                    ReportStatus(
                        "Database unavailable. Events remain "
                        + "queued and will be retried.");

                warned = true;
                await Task.Delay(500, stop.Token);
            }
        }
    }

    private async Task WriteLoop()
    {
        try
        {
            await Retry(repository.Initialize);

            await foreach (
                EventRecord item in
                queue.Reader.ReadAllAsync(stop.Token))
            {
                await Retry(() => repository.Append(item));
                Interlocked.Decrement(ref pending);
            }
        }
        catch (OperationCanceledException)
            when (stop.IsCancellationRequested)
        {
        }
    }

    /// <summary>Waits until no accepted events remain pending, or the caller cancels the wait.</summary>
    public async Task FlushAsync(
        CancellationToken cancellationToken = default)
    {
        while (Pending != 0)
        {
            if (worker.IsFaulted)
                await worker;

            await Task.Delay(20, cancellationToken);
        }

        if (worker.IsFaulted)
            await worker;
    }

    private void ReportStatus(string message)
    {
        Status = message;
        if (StatusChanged is not { } handlers) return;
        foreach (Action<string> handler in handlers.GetInvocationList())
        {
            try { handler(message); }
            catch (Exception) { /* A failed status display must not stop persistence. */ }
        }
    }

    /// <summary>Closes the queue and drains accepted events. An ongoing outage causes an I/O error on timeout.</summary>
    public async ValueTask DisposeAsync()
    {
        queue.Writer.TryComplete();

        try
        {
            await worker.WaitAsync(
                TimeSpan.FromSeconds(10));
        }
        catch (TimeoutException)
        {
            stop.Cancel();
            await worker;

            throw new IOException(
                $"Shutdown could not save {Pending} queued "
                + "events. Database remained unavailable.");
        }
        finally
        {
            stop.Dispose();
        }
    }
}
