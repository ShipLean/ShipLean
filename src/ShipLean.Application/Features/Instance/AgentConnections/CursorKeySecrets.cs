using Agoda.IoC.Core;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Instance.AgentConnections;

// The Cursor API key at rest: ASP.NET Data Protection (keys are in Postgres) under a purpose of its own, so the signing secret's
// protector and every other one cannot open it. Rotating the key is an edit of the connection; nothing is read from a file.
[RegisterSingleton]
public sealed class CursorKeySecrets(IDataProtectionProvider provider)
{
    public const string Purpose = "ShipLean.Agents.Connections.CursorKey.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    public string Protect(string key) => _protector.Protect(key);

    public string Unprotect(string protectedKey)
    {
        try
        {
            return _protector.Unprotect(protectedKey);
        }
        catch (CryptographicException)
        {
            throw ApiException.NotConfigured("A saved Cursor API key can no longer be read. Enter the key again in Instance settings.");
        }
    }
}
