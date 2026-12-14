using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Messaging_App.Configuration;

namespace Messaging_App.Services;

public class EncryptionService
{
    public const string UNREADABLE_MESSAGE_TEXT = "This message couldn't be decrypted.";

    // AES-GCM values start with this; AES-CBC values, written before 0.2.0, are plain base64, which never contains a colon
    public const string GCM_PREFIX = "v2:";
    private const int GCM_NONCE_SIZE = 12;
    private const int GCM_TAG_SIZE = 16;
    private const int CBC_IV_SIZE = 16;
    private static readonly byte[] GCM_KEY_INFO = Encoding.UTF8.GetBytes("beacon message encryption v2");

    private readonly byte[] cbcKey;
    private readonly byte[] gcmKey;
    private readonly ILogger<EncryptionService> logger;

    public EncryptionService(IOptions<EncryptionSettings> encryptionSettings, ILogger<EncryptionService> logger)
    {
        byte[] secretKey = Encoding.UTF8.GetBytes(encryptionSettings.Value.SecretKey);
        cbcKey = SHA256.HashData(secretKey);
        gcmKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, secretKey, 32, [], GCM_KEY_INFO);
        this.logger = logger;
    }

    // the associated data ties a message to where it was sent, so a stored message copied to another row fails to decrypt
    public static string ChannelMessageContext(long channelId, long senderId)
    {
        return $"channel:{channelId}:sender:{senderId}";
    }

    public static string ConversationMessageContext(long conversationId, long senderId)
    {
        return $"conversation:{conversationId}:sender:{senderId}";
    }

    public string Encrypt(string plainText, string context)
    {
        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] payload = new byte[GCM_NONCE_SIZE + plainBytes.Length + GCM_TAG_SIZE];
        Span<byte> nonce = payload.AsSpan(0, GCM_NONCE_SIZE);
        Span<byte> cipherBytes = payload.AsSpan(GCM_NONCE_SIZE, plainBytes.Length);
        Span<byte> tag = payload.AsSpan(GCM_NONCE_SIZE + plainBytes.Length, GCM_TAG_SIZE);

        RandomNumberGenerator.Fill(nonce);

        using(AesGcm aesGcm = new AesGcm(gcmKey, GCM_TAG_SIZE))
        {
            aesGcm.Encrypt(nonce, plainBytes, cipherBytes, tag, Encoding.UTF8.GetBytes(context));
        }

        return GCM_PREFIX + Convert.ToBase64String(payload);
    }

    // a message that can't be decrypted, because it was changed, moved or damaged, shows as UNREADABLE_MESSAGE_TEXT
    // instead of failing the whole message list
    public string Decrypt(string storedText, string context)
    {
        if(TryDecrypt(storedText, context, out string plainText))
        {
            return plainText;
        }

        logger.LogWarning("Couldn't decrypt a message ({Context})", context);
        return UNREADABLE_MESSAGE_TEXT;
    }

    public bool TryDecrypt(string storedText, string context, out string plainText)
    {
        try
        {
            plainText = storedText.StartsWith(GCM_PREFIX, StringComparison.Ordinal) ? DecryptGcm(storedText.Substring(GCM_PREFIX.Length), context) : DecryptCbc(storedText);
            return true;
        }
        catch(Exception exception) when(exception is CryptographicException or FormatException)
        {
            plainText = string.Empty;
            return false;
        }
    }

    private string DecryptGcm(string encodedPayload, string context)
    {
        byte[] payload = Convert.FromBase64String(encodedPayload);

        if(payload.Length < GCM_NONCE_SIZE + GCM_TAG_SIZE)
        {
            throw new CryptographicException("The encrypted message is too short.");
        }

        int cipherLength = payload.Length - GCM_NONCE_SIZE - GCM_TAG_SIZE;
        ReadOnlySpan<byte> nonce = payload.AsSpan(0, GCM_NONCE_SIZE);
        ReadOnlySpan<byte> cipherBytes = payload.AsSpan(GCM_NONCE_SIZE, cipherLength);
        ReadOnlySpan<byte> tag = payload.AsSpan(GCM_NONCE_SIZE + cipherLength, GCM_TAG_SIZE);
        byte[] plainBytes = new byte[cipherLength];

        using(AesGcm aesGcm = new AesGcm(gcmKey, GCM_TAG_SIZE))
        {
            aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes, Encoding.UTF8.GetBytes(context));
        }

        return Encoding.UTF8.GetString(plainBytes);
    }

    // only reads: AES-CBC values are re-encrypted with AES-GCM by MessageReEncryptionService
    private string DecryptCbc(string encodedPayload)
    {
        byte[] payload = Convert.FromBase64String(encodedPayload);

        if(payload.Length < CBC_IV_SIZE * 2)
        {
            throw new CryptographicException("The encrypted message is too short.");
        }

        byte[] iv = payload[..CBC_IV_SIZE];
        byte[] cipherBytes = payload[CBC_IV_SIZE..];
        byte[] plainBytes;

        using(Aes aes = Aes.Create())
        {
            aes.Key = cbcKey;
            plainBytes = aes.DecryptCbc(cipherBytes, iv);
        }

        return Encoding.UTF8.GetString(plainBytes);
    }
}
