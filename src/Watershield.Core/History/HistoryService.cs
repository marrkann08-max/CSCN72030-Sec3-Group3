using System.Text;
using Watershield.Core.Security;

namespace Watershield.Core.History;

/// <summary>Authorizes and runs history queries and CSV exports off the UI thread.</summary>
public sealed class HistoryService
{
    private readonly IEventRepository repository;
    private readonly AuthService auth;

    /// <summary>Uses the supplied repository and the current authenticated session for history operations.</summary>
    public HistoryService(
        IEventRepository repository, AuthService auth)
    {
        this.repository = repository;
        this.auth = auth;
    }

    /// <summary>Reads a page of events. Pass the filter from <see cref="BeginSearchAsync"/> for stable paging.</summary>
    public Task<IReadOnlyList<EventRecord>> SearchAsync(
        HistoryFilter filter, int offset = 0, int limit = 100)
    {
        auth.Require(Permission.History);

        return Task.Run(() =>
        {
            auth.Require(Permission.History);
            return repository.Query(filter, offset, limit);
        });
    }

    /// <summary>Returns the first page and the captured filter to use for subsequent pages and export.</summary>
    public Task<(HistoryFilter Filter, IReadOnlyList<EventRecord> Rows)> BeginSearchAsync(
        HistoryFilter filter, int limit)
    {
        auth.Require(Permission.History);
        return Task.Run(() =>
        {
            auth.Require(Permission.History);
            HistoryFilter snapshot = repository.CaptureHistorySnapshot(filter);
            return (snapshot, repository.Query(snapshot, 0, limit));
        });
    }

    /// <summary>Exports all filtered rows with a header and returns the number of records written.</summary>
    /// <remarks>The destination is replaced after writing succeeds. A failed export keeps the previous file.</remarks>
    public Task<int> ExportAsync(
        string path, HistoryFilter filter)
    {
        auth.Require(Permission.History);

        return Task.Run(() =>
        {
            auth.Require(Permission.History);
            if (filter.FromUtc > filter.ToUtc)
                throw new ArgumentException("Check the date range.");
            int count = 0;
            string destination = Path.GetFullPath(path);
            string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writer = new StreamWriter(temporary, false, new UTF8Encoding(true)))
                {
                    writer.WriteLine("Id,TimestampUtc,Source,Type,Severity,User,Message,Payload");
                    repository.Visit(filter, row =>
                    {
                        auth.Require(Permission.History);
                        writer.WriteLine(string.Join(",", new[]
                        {
                            row.Id, row.TimestampUtc.ToString("O"),
                            row.Source, row.Type, row.Severity,
                            row.User, row.Message, row.Payload
                        }.Select(Cell)));

                        count++;
                    });
                }
                auth.Require(Permission.History);
                File.Move(temporary, destination, overwrite: true);
                return count;
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        });
    }

    /// <summary>Quotes a CSV field, escapes embedded quotes and prefixes spreadsheet formula text.</summary>
    public static string Cell(string value)
    {
        string trimmed = value.TrimStart();

        if (trimmed.Length > 0
            && ("=+-@".Contains(trimmed[0])
                || value[0] is '\t' or '\r' or '\n'))
            value = "'" + value;

        return "\""
            + value.Replace("\"", "\"\"")
            + "\"";
    }
}
