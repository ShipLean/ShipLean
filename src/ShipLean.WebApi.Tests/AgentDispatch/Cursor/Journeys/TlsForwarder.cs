using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Journeys;

// An https front for the test host: the stdio relay only talks https, and the host listens on plain http. It listens on loopback with a certificate of its
// own (CertFile is what the relay trusts through SSL_CERT_FILE) and passes each request on to the host: method, path, Authorization, Accept, Content-Type and body. It drops the query string and every other request or
// response header (Mcp-Session-Id, for one), which is fine for the stateless /mcp today.
internal sealed class TlsForwarder : IAsyncDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("forwarder").FullName;
    private readonly HttpClient _upstream = new();
    private WebApplication? _app;
    private X509Certificate2? _certificate;

    public string CertFile => Path.Combine(_dir, "ca.pem");

    public string Url { get; private set; } = "";

    public async Task StartAsync(string hostUrl)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        using var cert = request.CreateSelfSigned(TimeProvider.System.GetUtcNow().AddDays(-1), TimeProvider.System.GetUtcNow().AddDays(1));
        await File.WriteAllTextAsync(CertFile, cert.ExportCertificatePem());
        _certificate = X509CertificateLoader.LoadPkcs12(cert.Export(X509ContentType.Pfx), null);

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0, l => l.UseHttps(_certificate)));
        _app = builder.Build();
        _app.Run(async context =>
        {
            using var forward = new HttpRequestMessage(new HttpMethod(context.Request.Method), hostUrl.TrimEnd('/') + context.Request.Path);
            var body = await new StreamReader(context.Request.Body, Encoding.UTF8).ReadToEndAsync();
            forward.Content = new StringContent(body, Encoding.UTF8, context.Request.ContentType is { } type ? MediaTypeHeaderValue.Parse(type).MediaType : "application/json");
            forward.Headers.TryAddWithoutValidation("Authorization", context.Request.Headers.Authorization.ToString());
            forward.Headers.TryAddWithoutValidation("Accept", context.Request.Headers.Accept.ToString());
            using var answer = await _upstream.SendAsync(forward, context.RequestAborted);
            context.Response.StatusCode = (int)answer.StatusCode;
            context.Response.ContentType = answer.Content.Headers.ContentType?.ToString();
            await context.Response.WriteAsync(await answer.Content.ReadAsStringAsync(context.RequestAborted));
        });
        await _app.StartAsync();
        Url = _app.Urls.First().Replace("[::1]", "127.0.0.1", StringComparison.Ordinal);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }

        _certificate?.Dispose();
        _upstream.Dispose();
        Directory.Delete(_dir, recursive: true);
    }
}
