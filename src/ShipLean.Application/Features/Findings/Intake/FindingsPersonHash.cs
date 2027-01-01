using System.Security.Cryptography;
using System.Text;

namespace ShipLean.Application.Features.Findings.Intake;

// A person as K3 stores them. The raw id goes no further than this.
internal static class FindingsPersonHash
{
    public static byte[] Of(Guid salt, string installation, string person)
        => SHA256.HashData(Encoding.UTF8.GetBytes($"{salt:D}\n{installation}\n{person}"));
}
