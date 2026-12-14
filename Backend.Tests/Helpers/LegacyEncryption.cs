namespace Backend.Tests.Helpers;

// a message stored with AES-256-CBC, the format before 0.2.0, under the tests' encryption key; CBC has no associated data,
// so it decrypts in any row
public static class LegacyEncryption
{
    public const string CBC_TEXT = "AAECAwQFBgcICQoLDA0ODxKZ1qHh8SsdVoTPBDPA5vJ1Jij8faGhbVPuJ5+ARSUS";
    public const string PLAIN_TEXT = "Hello from before AES-GCM";

    public static string FlipLastByte(string storedText, string prefix = "")
    {
        byte[] payload = Convert.FromBase64String(storedText.Substring(prefix.Length));
        payload[^1] ^= 0xFF;

        return prefix + Convert.ToBase64String(payload);
    }
}
