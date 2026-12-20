using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch.Transports;

// The linear-compatible connection's transport: the signed webhook, the way Linear sends it (headers checked against
// https://linear.app/developers/webhooks). webhookTimestamp and webhookId go into the body at send time and the signature covers
// exactly the bytes sent. A 200 is sent; anything else (another status, a redirect, a timeout, no connection) is a failure.
public sealed class LinearWebhookTransport(IHttpClientFactory httpClients, TimeProvider time) : IAgentTransport
{
    private static readonly JsonSerializerOptions BodyOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public string Type => AgentConnectionTypes.LinearCompatible;

    // The receiver's HTTP status (null when nothing was sent) and the raw error, null when the receiver answered 200.
    public async Task<AgentSendResult> SendAsync(AgentDeliveryRow row, AgentConnection connection, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(connection.ReceiverUrl, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))
        {
            return new AgentSendResult.Failed(null, "The receiver URL is not an http(s) address.");
        }

        var sentAt = time.GetUtcNow().ToUnixTimeMilliseconds();
        var body = JsonNode.Parse(row.Body)!.AsObject();
        body["webhookTimestamp"] = sentAt;
        body["webhookId"] = connection.Id.ToString();
        var bytes = Encoding.UTF8.GetBytes(body.ToJsonString(BodyOptions));

        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new ByteArrayContent(bytes) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue("utf-8"));
        request.Headers.TryAddWithoutValidation("Linear-Delivery", row.Id.ToString());
        request.Headers.TryAddWithoutValidation("Linear-Event", AgentDeliverer.EventHeaderValue);
        request.Headers.TryAddWithoutValidation(LinearSignature.Header, LinearSignature.Sign(connection.SigningSecret, bytes));
        request.Headers.TryAddWithoutValidation("Linear-Timestamp", sentAt.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Headers.UserAgent.ParseAdd("Linear-Webhook");

        using var response = await httpClients.CreateClient(AgentDeliverer.HttpClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var status = (int)response.StatusCode;
        return response.StatusCode == HttpStatusCode.OK
            ? new AgentSendResult.Sent(status)
            : new AgentSendResult.Failed(status, $"The receiver answered {status} {response.StatusCode}.");
    }

    // A webhook receiver is told of the end through the session's own deliveries; nothing more to do.
    public Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken) => Task.CompletedTask;
}
