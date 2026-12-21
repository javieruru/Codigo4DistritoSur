namespace Codigo4.Launcher;

/// <summary>
/// Clave pública de confianza para validar la firma del manifiesto (ECDSA P-256, SubjectPublicKeyInfo en Base64).
/// Se completa una sola vez con la salida de «Codigo4.ReleaseTool keygen». La clave PRIVADA no va nunca en el repositorio.
/// Mientras esté vacía, el iniciador rechaza toda actualización (pero igual abre el juego instalado).
/// </summary>
internal static class TrustedKey
{
    public const string PublicKeySpkiBase64 = "";
}
