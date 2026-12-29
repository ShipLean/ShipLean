using System.Net;
using System.Net.Http.Headers;
using System.Text;
using ShipLean.Contracts.TaskChanges;

namespace ShipLean.Application.Features.TaskChanges.Hosts;

// One GET to a code host. Status is the HTTP status, or 0 when the call failed on the network, timed out, was refused by the
// header rules (a token they won't take) or came back larger than MaxBody. Body is read only on a success status. RetryIn is
// set on a rate-limited reply (429) when the host said how long to wait.
internal sealed record CodeHostReply(int Status, string? Body, string? NextPage, TimeSpan? RetryIn = null)
{
    public const int MaxBody = 8 * 1024 * 1024;

    public bool Ok => Status is >= 200 and < 300;

    public static async Task<CodeHostReply> GetAsync(HttpClient client, Uri url, Action<HttpRequestMessage> decorate, CancellationToken cancellationToken)
    {
        // The client's own timeout ends when the headers arrive, so it is applied here to the whole call: a body that stalls must
        // not hold the caller forever.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(client.Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("ShipLean", "1"));
            decorate(request);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            var status = (int)response.StatusCode;
            if (IsRateLimit(response))
            {
                return new CodeHostReply((int)HttpStatusCode.TooManyRequests, null, null, RetryInOf(response));
            }

            if (!response.IsSuccessStatusCode)
            {
                return new CodeHostReply(status, null, null);
            }

            var next = response.Headers.TryGetValues("x-next-page", out var values) ? values.FirstOrDefault() : null;
            var body = await ReadAsync(response.Content, limit.Token);
            return body is null ? new CodeHostReply(0, null, null) : new CodeHostReply(status, body, next);
        }
        // FormatException: a token the header rules refuse. Its message quotes the value, so it is dropped here, not logged.
        catch (Exception exception) when (exception is HttpRequestException or IOException or NotSupportedException or FormatException
                                          || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return new CodeHostReply(0, null, null);
        }
    }

    // 429, or the 403 GitHub sends for its primary and secondary limits (Retry-After, or x-ratelimit-remaining: 0). Reported as
    // 429 so a caller can stop instead of treating the repository as unreadable.
    private static bool IsRateLimit(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return true;
        }

        return response.StatusCode == HttpStatusCode.Forbidden
               && (response.Headers.RetryAfter is not null
                   || (response.Headers.TryGetValues("x-ratelimit-remaining", out var remaining) && remaining.FirstOrDefault() == "0"));
    }

    // How long the host asked us to wait: Retry-After (seconds or a date), else the reset time of an exhausted primary limit
    // (GitHub's x-ratelimit-reset, GitLab's ratelimit-reset, both Unix seconds) measured from the reply's Date. Null when it
    // said neither, or when a date has already passed.
    private static TimeSpan? RetryInOf(HttpResponseMessage response)
    {
        var sent = response.Headers.Date;
        if (response.Headers.RetryAfter is { } retryAfter)
        {
            if (retryAfter.Delta is { } delta)
            {
                return delta;
            }

            if (retryAfter.Date is { } date && sent is { } at && date > at)
            {
                return date - at;
            }
        }

        foreach (var name in (string[])["x-ratelimit-reset", "ratelimit-reset"])
        {
            if (sent is { } at && response.Headers.TryGetValues(name, out var values)
                && long.TryParse(values.FirstOrDefault(), out var seconds) && DateTimeOffset.FromUnixTimeSeconds(seconds) is var reset && reset > at)
            {
                return reset - at;
            }
        }

        return null;
    }

    // The body as text, or null when it is over MaxBody.
    private static async Task<string?> ReadAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16384];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            buffer.Write(chunk.AsSpan(0, read));
            if (buffer.Length > MaxBody)
            {
                return null;
            }
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    // The answer for a read that did not succeed. RepositoryStatus is the repository's own status, asked for when the host
    // answers 404 for a missing repository and a missing commit alike: only a repository that answers can have a missing commit.
    public static CommitReadStatus FailureOf(int status, int? repositoryStatus)
        => status switch
        {
            (int)HttpStatusCode.NotFound => repositoryStatus is >= 200 and < 300 ? CommitReadStatus.Missing : CommitReadStatus.Unreadable,
            (int)HttpStatusCode.UnprocessableEntity => CommitReadStatus.Missing,
            _ => CommitReadStatus.Unreadable,
        };
}
