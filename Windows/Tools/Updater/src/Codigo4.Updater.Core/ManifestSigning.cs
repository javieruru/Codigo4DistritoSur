using System.Security.Cryptography;
using System.Text;

namespace Codigo4.Updater;

/// <summary>
/// Firma del manifiesto: ECDSA P-256 con SHA-256 (System.Security.Cryptography de .NET).
/// La firma cubre los bytes exactos de manifest.json. La clave privada nunca sale del equipo de publicación;
/// el iniciador solo lleva la clave pública (SubjectPublicKeyInfo en Base64).
/// </summary>
public static class ManifestSigning
{
    public static (string PrivatePkcs8Base64, string PublicSpkiBase64) GenerateKeyPair()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (Convert.ToBase64String(key.ExportPkcs8PrivateKey()),
                Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
    }

    public static string Sign(byte[] data, string privatePkcs8Base64)
    {
        using var key = ECDsa.Create();
        key.ImportPkcs8PrivateKey(Convert.FromBase64String(privatePkcs8Base64.Trim()), out _);
        return Convert.ToBase64String(key.SignData(data, HashAlgorithmName.SHA256));
    }

    public static bool Verify(byte[] data, string signatureBase64, string publicSpkiBase64)
    {
        if (string.IsNullOrWhiteSpace(publicSpkiBase64) || string.IsNullOrWhiteSpace(signatureBase64)) return false;
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicSpkiBase64.Trim()), out _);
            return key.VerifyData(data, Convert.FromBase64String(signatureBase64.Trim()), HashAlgorithmName.SHA256);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException)
        {
            return false;
        }
    }

    public static bool Verify(byte[] data, byte[] signatureFileBytes, string publicSpkiBase64) =>
        Verify(data, Encoding.ASCII.GetString(signatureFileBytes), publicSpkiBase64);
}
