using Messaging_App.Configuration;
using Messaging_App.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Backend.Tests.Unit;

public class EncryptionServiceTests
{
    private const string SECRET_KEY = "test-encryption-key-32-chars-min";

    // made with AES-256-CBC before AES-GCM was added, so stored messages from older versions stay readable
    private const string LEGACY_CBC_TEXT = "AAECAwQFBgcICQoLDA0ODxKZ1qHh8SsdVoTPBDPA5vJ1Jij8faGhbVPuJ5+ARSUS";
    private const string LEGACY_PLAIN_TEXT = "Hello from before AES-GCM";

    private static readonly string CHANNEL_CONTEXT = EncryptionService.ChannelMessageContext(1, 2);

    private readonly EncryptionService encryptionService = CreateService(SECRET_KEY);

    private static EncryptionService CreateService(string secretKey)
    {
        IOptions<EncryptionSettings> settings = Options.Create(new EncryptionSettings{SecretKey = secretKey});

        return new EncryptionService(settings, NullLogger<EncryptionService>.Instance);
    }

    private static string FlipLastByte(string storedText, string prefix = "")
    {
        byte[] payload = Convert.FromBase64String(storedText.Substring(prefix.Length));
        payload[^1] ^= 0xFF;

        return prefix + Convert.ToBase64String(payload);
    }

    //AES-GCM
    [Fact]
    public void Decrypt_GcmText_ReturnsOriginalPlainText()
    {
        //arrange
        string original = "Hello, unit testing! 👋";

        //act
        string encrypted = encryptionService.EncryptGcm(original, CHANNEL_CONTEXT);
        string decrypted = encryptionService.Decrypt(encrypted, CHANNEL_CONTEXT);

        //assert
        Assert.StartsWith("v2:", encrypted);
        Assert.Equal(original, decrypted);
    }

    [Fact]
    public void EncryptGcm_SamePlainTextTwice_ReturnsDifferentText()
    {
        //act
        string encrypted1 = encryptionService.EncryptGcm("Hello", CHANNEL_CONTEXT);
        string encrypted2 = encryptionService.EncryptGcm("Hello", CHANNEL_CONTEXT);

        //assert
        Assert.NotEqual(encrypted1, encrypted2);
    }

    [Fact]
    public void EncryptGcm_EmptyText_RoundTrips()
    {
        //act
        string encrypted = encryptionService.EncryptGcm(string.Empty, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(string.Empty, encryptionService.Decrypt(encrypted, CHANNEL_CONTEXT));
    }

    [Fact]
    public void Decrypt_TamperedGcmText_ReturnsUnreadableText()
    {
        //arrange
        string tampered = FlipLastByte(encryptionService.EncryptGcm("Hello", CHANNEL_CONTEXT), "v2:");

        //act
        string decrypted = encryptionService.Decrypt(tampered, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(EncryptionService.UNREADABLE_MESSAGE_TEXT, decrypted);
    }

    [Fact]
    public void Decrypt_GcmTextWithAnotherContext_ReturnsUnreadableText()
    {
        //arrange
        string encrypted = encryptionService.EncryptGcm("Hello", EncryptionService.ConversationMessageContext(5, 2));

        //act
        string decrypted = encryptionService.Decrypt(encrypted, EncryptionService.ConversationMessageContext(6, 2));

        //assert
        Assert.Equal(EncryptionService.UNREADABLE_MESSAGE_TEXT, decrypted);
    }

    [Fact]
    public void Decrypt_GcmTextWithWrongKey_ReturnsUnreadableText()
    {
        //arrange
        string encrypted = encryptionService.EncryptGcm("Hello", CHANNEL_CONTEXT);
        EncryptionService otherService = CreateService("another-encryption-key-32-chars!");

        //act
        string decrypted = otherService.Decrypt(encrypted, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(EncryptionService.UNREADABLE_MESSAGE_TEXT, decrypted);
    }

    [Theory]
    [InlineData("v2:")]
    [InlineData("v2:AAAA")]
    [InlineData("v2:not base64!")]
    public void Decrypt_MalformedGcmText_ReturnsUnreadableText(string storedText)
    {
        //act
        string decrypted = encryptionService.Decrypt(storedText, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(EncryptionService.UNREADABLE_MESSAGE_TEXT, decrypted);
    }

    [Fact]
    public void MessageContexts_ForChannelsAndConversations_AreDifferent()
    {
        //assert
        Assert.NotEqual(EncryptionService.ChannelMessageContext(1, 2), EncryptionService.ConversationMessageContext(1, 2));
        Assert.NotEqual(EncryptionService.ChannelMessageContext(1, 2), EncryptionService.ChannelMessageContext(1, 3));
    }

    //AES-CBC, the format before AES-GCM
    [Fact]
    public void Decrypt_LegacyCbcText_ReturnsOriginalPlainText()
    {
        //act
        string decrypted = encryptionService.Decrypt(LEGACY_CBC_TEXT, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(LEGACY_PLAIN_TEXT, decrypted);
    }

    [Fact]
    public void Decrypt_CbcText_ReturnsOriginalPlainText()
    {
        //arrange
        string original = "Hello, unit testing!";

        //act
        string encrypted = encryptionService.Encrypt(original);
        string decrypted = encryptionService.Decrypt(encrypted, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(original, decrypted);
    }

    [Fact]
    public void Encrypt_SamePlainTextTwice_ReturnsDifferentText()
    {
        //act
        string encrypted1 = encryptionService.Encrypt("Hello, unit testing!");
        string encrypted2 = encryptionService.Encrypt("Hello, unit testing!");

        //assert
        Assert.NotEqual(encrypted1, encrypted2);
    }

    [Fact]
    public void Decrypt_TamperedCbcText_ReturnsUnreadableText()
    {
        //act
        string decrypted = encryptionService.Decrypt(FlipLastByte(LEGACY_CBC_TEXT), CHANNEL_CONTEXT);

        //assert
        Assert.Equal(EncryptionService.UNREADABLE_MESSAGE_TEXT, decrypted);
    }

    [Theory]
    [InlineData("Not a valid base64 string!")]
    [InlineData("AAAA")]
    [InlineData("")]
    public void Decrypt_MalformedCbcText_ReturnsUnreadableText(string storedText)
    {
        //act
        string decrypted = encryptionService.Decrypt(storedText, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(EncryptionService.UNREADABLE_MESSAGE_TEXT, decrypted);
    }
}
