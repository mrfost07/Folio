using System.Security.Cryptography;
using System.Text;

namespace Folio.Services;

/// <summary>
/// Proves that an installer was released by the owner of Folio's update key.
/// The SHA-256 in the feed only proves an intact download: whoever can change
/// the feed can change the hash too. The signature covers the version and the
/// processor type as well, so an old installer cannot be offered as a new one.
/// scripts/Publish-FolioRelease.ps1 creates it.
/// </summary>
internal static class UpdateSignature
{
    /// <summary>
    /// ECDSA P-256 public key (SubjectPublicKeyInfo, Base64), written by
    /// scripts/New-FolioUpdateKey.ps1. The private key never enters this
    /// repository or GitHub.
    /// </summary>
    internal const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEY7JN2Uf6N160+hhA+dnncEn6D0hhnaX9r/L2AZlpfCXm08v8CP4dyNJfhlEaG5ZWOL/R/o1D/0SWbvNYHmV5rA==";

    internal static byte[] BuildPayload(string version, string architecture, string sha256) =>
        Encoding.UTF8.GetBytes(
            $"folio-update-v1\n{version}\n{architecture}\n{sha256.ToUpperInvariant()}");

    internal static bool IsValid(
        string version,
        string architecture,
        string sha256,
        string? signature,
        string publicKey)
    {
        if (string.IsNullOrWhiteSpace(signature) || string.IsNullOrWhiteSpace(publicKey))
        {
            return false;
        }

        try
        {
            using ECDsa key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            return key.VerifyData(
                BuildPayload(version, architecture, sha256),
                Convert.FromBase64String(signature.Trim()),
                HashAlgorithmName.SHA256);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return false;
        }
    }
}
