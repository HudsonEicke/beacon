using Backend.Tests.Helpers;
using Messaging_App.Configuration;
using Messaging_App.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Backend.Tests.Unit;

public class EncryptionServiceTests
{
    private const string SECRET_KEY = "test-encryption-key-32-chars-min";

    private static readonly string CHANNEL_CONTEXT = EncryptionService.ChannelMessageContext(1, 2);

    private readonly EncryptionService encryptionService = CreateService(SECRET_KEY);

    private static EncryptionService CreateService(string secretKey)
    {
        IOptions<EncryptionSettings> settings = Options.Create(new EncryptionSettings{SecretKey = secretKey});

        return new EncryptionService(settings, NullLogger<EncryptionService>.Instance);
    }

    //AES-GCM, the format since 0.2.0
    [Fact]
    public void Decrypt_EncryptedText_ReturnsOriginalPlainText()
    {
        //arrange
        string original = "Hello, unit testing! 👋";

        //act
        string encrypted = encryptionService.Encrypt(original, CHANNEL_CONTEXT);
        string decrypted = encryptionService.Decrypt(encrypted, CHANNEL_CONTEXT);

        //assert
        Assert.StartsWith("v2:", encrypted);
        Assert.Equal(original, decrypted);
    }

    [Fact]
    public void Encrypt_SamePlainTextTwice_ReturnsDifferentText()
    {
        //act
        string encrypted1 = encryptionService.Encrypt("Hello", CHANNEL_CONTEXT);
        string encrypted2 = encryptionService.Encrypt("Hello", CHANNEL_CONTEXT);

        //assert
        Assert.NotEqual(encrypted1, encrypted2);
    }

    [Fact]
    public void Encrypt_EmptyText_RoundTrips()
    {
        //act
        string encrypted = encryptionService.Encrypt(string.Empty, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(string.Empty, encryptionService.Decrypt(encrypted, CHANNEL_CONTEXT));
    }

    [Fact]
    public void Decrypt_TamperedGcmText_ReturnsUnreadableText()
    {
        //arrange
        string tampered = LegacyEncryption.FlipLastByte(encryptionService.Encrypt("Hello", CHANNEL_CONTEXT), "v2:");

        //act
        string decrypted = encryptionService.Decrypt(tampered, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(EncryptionService.UNREADABLE_MESSAGE_TEXT, decrypted);
    }

    [Fact]
    public void Decrypt_GcmTextWithAnotherContext_ReturnsUnreadableText()
    {
        //arrange
        string encrypted = encryptionService.Encrypt("Hello", EncryptionService.ConversationMessageContext(5, 2));

        //act
        string decrypted = encryptionService.Decrypt(encrypted, EncryptionService.ConversationMessageContext(6, 2));

        //assert
        Assert.Equal(EncryptionService.UNREADABLE_MESSAGE_TEXT, decrypted);
    }

    [Fact]
    public void Decrypt_GcmTextWithWrongKey_ReturnsUnreadableText()
    {
        //arrange
        string encrypted = encryptionService.Encrypt("Hello", CHANNEL_CONTEXT);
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
    public void TryDecrypt_ReadableText_ReturnsTrueWithPlainText()
    {
        //arrange
        string encrypted = encryptionService.Encrypt("Hello", CHANNEL_CONTEXT);

        //act
        bool isDecrypted = encryptionService.TryDecrypt(encrypted, CHANNEL_CONTEXT, out string plainText);

        //assert
        Assert.True(isDecrypted);
        Assert.Equal("Hello", plainText);
    }

    [Fact]
    public void TryDecrypt_UnreadableText_ReturnsFalse()
    {
        //arrange
        string tampered = LegacyEncryption.FlipLastByte(encryptionService.Encrypt("Hello", CHANNEL_CONTEXT), "v2:");

        //act
        bool isDecrypted = encryptionService.TryDecrypt(tampered, CHANNEL_CONTEXT, out string plainText);

        //assert
        Assert.False(isDecrypted);
        Assert.Empty(plainText);
    }

    [Fact]
    public void MessageContexts_ForChannelsAndConversations_AreDifferent()
    {
        //assert
        Assert.NotEqual(EncryptionService.ChannelMessageContext(1, 2), EncryptionService.ConversationMessageContext(1, 2));
        Assert.NotEqual(EncryptionService.ChannelMessageContext(1, 2), EncryptionService.ChannelMessageContext(1, 3));
    }

    //AES-CBC, the format before 0.2.0, which is only read
    [Fact]
    public void Decrypt_LegacyCbcText_ReturnsOriginalPlainText()
    {
        //act
        string decrypted = encryptionService.Decrypt(LegacyEncryption.CBC_TEXT, CHANNEL_CONTEXT);

        //assert
        Assert.Equal(LegacyEncryption.PLAIN_TEXT, decrypted);
    }

    [Fact]
    public void Decrypt_TamperedCbcText_ReturnsUnreadableText()
    {
        //act
        string decrypted = encryptionService.Decrypt(LegacyEncryption.FlipLastByte(LegacyEncryption.CBC_TEXT), CHANNEL_CONTEXT);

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
