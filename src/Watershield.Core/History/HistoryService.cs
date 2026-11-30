using System.Text;
using Watershield.Core.Security;

namespace Watershield.Core.History;

public sealed class HistoryService
{
    private readonly IEventRepository repository;
    private readonly AuthService auth;

    public HistoryService(
        IEventRepository repository, AuthService auth)
    {
        this.repository = repository;
        this.auth = auth;
    }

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

    public Task<int> ExportAsync(
        string path, HistoryFilter filter)
    {
        auth.Require(Permission.History);

        return Task.Run(() =>
        {
            auth.Require(Permission.History);
            int count = 0;

            using var writer = new StreamWriter(
                path, false, new UTF8Encoding(true));

            writer.WriteLine(
                "Id,TimestampUtc,Source,Type,"
                + "Severity,User,Message,Payload");

            var bounded = filter with
            {
                ToUtc = filter.ToUtc > DateTimeOffset.UtcNow
                    ? DateTimeOffset.UtcNow
                    : filter.ToUtc
            };

            repository.Visit(bounded, row =>
            {
                auth.Require(Permission.History);

                writer.WriteLine(string.Join(
                    ",",
                    new[]
                    {
                        row.Id,
                        row.TimestampUtc.ToString("O"),
                        row.Source,
                        row.Type,
                        row.Severity,
                        row.User,
                        row.Message,
                        row.Payload
                    }.Select(Cell)));

                count++;
            });

            return count;
        });
    }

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
