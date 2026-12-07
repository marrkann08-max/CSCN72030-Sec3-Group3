using System.Text.Json;
using System.Threading.Channels;
using System.Data.Common;

namespace Watershield.Core.History;

public sealed class EventLogger : IAsyncDisposable
{
    private readonly IEventRepository repository;

    private readonly Channel<EventRecord> queue =
        Channel.CreateBounded<EventRecord>(10000);

    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private int pending;

    public int Pending => Volatile.Read(ref pending);

    public string Status { get; private set; } = "";

    public event Action<string>? StatusChanged;

    public EventLogger(IEventRepository repository)
    {
        this.repository = repository;
        worker = Task.Run(WriteLoop);
    }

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
