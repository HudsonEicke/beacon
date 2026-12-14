using System.Net.Http.Json;
using Backend.Tests.Helpers;
using Messaging_App.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Backend.Tests.Integration;

public class MessageReEncryptionServiceTests : IntegrationTestBase
{
    public MessageReEncryptionServiceTests(TestWebApplicationFactory factory) : base(factory)
    {
    }

    private async Task RunReEncryption()
    {
        MessageReEncryptionService reEncryptionService = factory.Services.GetServices<IHostedService>().OfType<MessageReEncryptionService>().Single();
        await reEncryptionService.RunReEncryption(TestContext.Current.CancellationToken);
    }

    private async Task<long> SendChannelMessage(string username)
    {
        (string token, long serverId) = await CreateServerAndGetId(username);
        long channelId = await CreateChannel(token, serverId, "general");

        return await SendMessage(token, channelId, "placeholder");
    }

    private async Task SetChannelMessageText(long messageId, string storedText)
    {
        await WithDatabase(async db => await db.Messages.Where(message => message.id == messageId).ExecuteUpdateAsync(setters => setters.SetProperty(message => message.messageText, storedText), TestContext.Current.CancellationToken));
    }

    private async Task<string> GetChannelMessageText(long messageId)
    {
        return await WithDatabase(async db => await db.Messages.Where(message => message.id == messageId).Select(message => message.messageText).SingleAsync(TestContext.Current.CancellationToken));
    }

    private async Task<string> GetConversationMessageText(long messageId)
    {
        return await WithDatabase(async db => await db.ConversationMessages.Where(message => message.id == messageId).Select(message => message.messageText).SingleAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RunReEncryption_LegacyMessagesInBothTables_ConvertsThemToGcmAndKeepsThemReadable()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("rechannel");
        long channelId = await CreateChannel(token, serverId, "general");
        long channelMessageId = await SendMessage(token, channelId, "placeholder");
        (string tokenA, _, long conversationId) = await CreateDmConversation("reconversation", "reconversationb");
        long conversationMessageId = await SendConversationMessage(tokenA, conversationId, "placeholder");
        await SetChannelMessageText(channelMessageId, LegacyEncryption.CBC_TEXT);
        await WithDatabase(async db => await db.ConversationMessages.Where(message => message.id == conversationMessageId).ExecuteUpdateAsync(setters => setters.SetProperty(message => message.messageText, LegacyEncryption.CBC_TEXT), TestContext.Current.CancellationToken));

        //act
        await RunReEncryption();

        //assert
        Assert.StartsWith(EncryptionService.GCM_PREFIX, await GetChannelMessageText(channelMessageId));
        Assert.StartsWith(EncryptionService.GCM_PREFIX, await GetConversationMessageText(conversationMessageId));
        List<MessageResult>? channelMessages = await (await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{channelId}/messages", token), TestContext.Current.CancellationToken)).Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);
        List<MessageResult>? conversationMessages = await (await client.SendAsync(CreateRequest(HttpMethod.Get, $"/conversations/{conversationId}/messages", tokenA), TestContext.Current.CancellationToken)).Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);
        Assert.NotNull(channelMessages);
        Assert.NotNull(conversationMessages);
        Assert.Equal(LegacyEncryption.PLAIN_TEXT, channelMessages.Single(message => message.id == channelMessageId).messageText);
        Assert.Equal(LegacyEncryption.PLAIN_TEXT, conversationMessages.Single(message => message.id == conversationMessageId).messageText);
    }

    [Fact]
    public async Task RunReEncryption_UndecryptableLegacyMessage_LeavesItAsItWas()
    {
        //arrange
        long messageId = await SendChannelMessage("reunreadable");
        string damagedText = LegacyEncryption.FlipLastByte(LegacyEncryption.CBC_TEXT);
        await SetChannelMessageText(messageId, damagedText);

        //act
        await RunReEncryption();

        //assert
        Assert.Equal(damagedText, await GetChannelMessageText(messageId));
    }

    [Fact]
    public async Task RunReEncryption_GcmMessage_LeavesItAsItWas()
    {
        //arrange
        long messageId = await SendChannelMessage("realreadygcm");
        string storedText = await GetChannelMessageText(messageId);

        //act
        await RunReEncryption();

        //assert
        Assert.Equal(storedText, await GetChannelMessageText(messageId));
    }

    [Fact]
    public async Task RunReEncryption_RunTwice_SecondRunChangesNothing()
    {
        //arrange
        long messageId = await SendChannelMessage("retwice");
        await SetChannelMessageText(messageId, LegacyEncryption.CBC_TEXT);
        await RunReEncryption();
        string convertedText = await GetChannelMessageText(messageId);

        //act
        await RunReEncryption();

        //assert
        Assert.StartsWith(EncryptionService.GCM_PREFIX, convertedText);
        Assert.Equal(convertedText, await GetChannelMessageText(messageId));
    }

    [Fact]
    public async Task ReplaceChannelMessageText_TextChangedSinceRead_LeavesNewText()
    {
        //arrange
        long messageId = await SendChannelMessage("rechangedchannel");
        string editedText = await GetChannelMessageText(messageId);

        //act
        int updatedRows = await WithDatabase(db => MessageReEncryptionService.ReplaceChannelMessageText(db, messageId, LegacyEncryption.CBC_TEXT, "v2:replacement", TestContext.Current.CancellationToken));

        //assert
        Assert.Equal(0, updatedRows);
        Assert.Equal(editedText, await GetChannelMessageText(messageId));
    }

    [Fact]
    public async Task ReplaceConversationMessageText_TextChangedSinceRead_LeavesNewText()
    {
        //arrange
        (string tokenA, _, long conversationId) = await CreateDmConversation("rechangedconv", "rechangedconvb");
        long messageId = await SendConversationMessage(tokenA, conversationId, "placeholder");
        string editedText = await GetConversationMessageText(messageId);

        //act
        int updatedRows = await WithDatabase(db => MessageReEncryptionService.ReplaceConversationMessageText(db, messageId, LegacyEncryption.CBC_TEXT, "v2:replacement", TestContext.Current.CancellationToken));

        //assert
        Assert.Equal(0, updatedRows);
        Assert.Equal(editedText, await GetConversationMessageText(messageId));
    }
}
