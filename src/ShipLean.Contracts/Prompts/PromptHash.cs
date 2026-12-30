using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ShipLean.Contracts.Prompts;

public static class PromptHash
{
    // Lowercase hex SHA-256 of the UTF-8 text with "\r\n" turned into "\n".
    public static string Of(string text)
        => Sha256(Encoding.UTF8.GetBytes(Lf(text)));

    // With no files, the hash of the text alone, so stored hashes stay valid. Else the SHA-256 of the JSON array
    // [text, name1, text1, …], line ends as above.
    public static string Of(string text, IReadOnlyList<PromptFile> files)
        => files.Count == 0
            ? Of(text)
            : Sha256(JsonSerializer.SerializeToUtf8Bytes(files.SelectMany(file => new[] { file.Name, Lf(file.Text) }).Prepend(Lf(text))));

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
