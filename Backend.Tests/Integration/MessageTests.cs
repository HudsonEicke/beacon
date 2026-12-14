using System.Net;
using System.Net.Http.Json;
using Backend.Tests.Helpers;
using Messaging_App.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Integration;

public class MessageTests : IntegrationTestBase
{
    public MessageTests(TestWebApplicationFactory factory) : base(factory)
    {
    }

    //GET MESSAGES
    [Fact]
    public async Task GetMessages_AsMember_ReturnsOkWithEmptyList()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mggetmsgs");
        long channelId = await CreateChannel(token, serverId, "general");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{channelId}/messages", token), TestContext.Current.CancellationToken);
        List<MessageResult>? result = await response.Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetMessages_AfterSendingMessage_ReturnsOkWithDecryptedMessage()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mggetmsgsafter");
        long channelId = await CreateChannel(token, serverId, "general");
        await SendMessage(token, channelId, "Hello world");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{channelId}/messages", token), TestContext.Current.CancellationToken);
        List<MessageResult>? result = await response.Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.Single(result);
        Assert.Equal("Hello world", result[0].messageText);
        Assert.Equal("mggetmsgsafter", result[0].senderUsername);
    }

    [Fact]
    public async Task GetMessages_AsNonMember_ReturnsForbidden()
    {
        //arrange
        (string ownerToken, long serverId) = await CreateServerAndGetId("mggetmsgsowner");
        long channelId = await CreateChannel(ownerToken, serverId, "general");
        string nonMemberToken = await RegisterAndGetToken("mggetmsgsnonem", "mggetmsgsnonem@email.com");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{channelId}/messages", nonMemberToken), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetMessages_WithNonExistentChannel_ReturnsNotFound()
    {
        //arrange
        string token = await RegisterAndGetToken("mggetmsgsnotf", "mggetmsgsnotf@email.com");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, "/channels/999999999/messages", token), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetMessages_WithoutToken_ReturnsUnauthorized()
    {
        //act
        HttpResponseMessage response = await client.GetAsync("/channels/1/messages", TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetMessages_AfterSendingMessage_ReturnsSenderProfileImage()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mggetmsgsimage");
        long channelId = await CreateChannel(token, serverId, "general");
        await client.SendAsync(CreateRequest(HttpMethod.Patch, "/users/me", token, new UpdateMeRequest { profileImageUrl = "https://example.com/mggetmsgsimage.png" }), TestContext.Current.CancellationToken);
        await SendMessage(token, channelId, "Hello world");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{channelId}/messages", token), TestContext.Current.CancellationToken);
        List<MessageResult>? result = await response.Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.Single(result);
        Assert.Equal("https://example.com/mggetmsgsimage.png", result[0].senderProfileImageUrl);
    }

    [Fact]
    public async Task SendMessage_WithProfileImage_ReturnsSenderProfileImage()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgsendmsgimage");
        long channelId = await CreateChannel(token, serverId, "general");
        await client.SendAsync(CreateRequest(HttpMethod.Patch, "/users/me", token, new UpdateMeRequest { profileImageUrl = "https://example.com/mgsendmsgimage.png" }), TestContext.Current.CancellationToken);

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{channelId}/messages", token, new SendMessageRequest { messageText = "Hello world" }), TestContext.Current.CancellationToken);
        SendMessageResult? result = await response.Content.ReadFromJsonAsync<SendMessageResult>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.Equal("https://example.com/mgsendmsgimage.png", result.senderProfileImageUrl);
    }

    [Fact]
    public async Task SendMessage_WithReplyTo_ReturnsReplyPreview()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgsendpreview");
        long targetId = await CreateChannel(token, serverId, "general");
        long originalMessageId = await SendMessage(token, targetId, "Original message");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{targetId}/messages", token, new SendMessageRequest { messageText = "Reply", replyToID = originalMessageId }), TestContext.Current.CancellationToken);
        SendMessageResult? result = await response.Content.ReadFromJsonAsync<SendMessageResult>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.NotNull(result.replyTo);
        Assert.Equal(originalMessageId, result.replyTo.id);
        Assert.Equal("Original message", result.replyTo.messageText);
        Assert.Equal("mgsendpreview", result.replyTo.senderUsername);
    }

    [Fact]
    public async Task GetMessages_WithReply_ReturnsReplyPreview()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mggetpreview");
        long targetId = await CreateChannel(token, serverId, "general");
        long originalMessageId = await SendMessage(token, targetId, "Original message");
        await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{targetId}/messages", token, new SendMessageRequest { messageText = "Reply", replyToID = originalMessageId }), TestContext.Current.CancellationToken);

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{targetId}/messages", token), TestContext.Current.CancellationToken);
        List<MessageResult>? result = await response.Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        MessageResult reply = result.Single(message => message.messageText == "Reply");
        MessageResult original = result.Single(message => message.messageText == "Original message");
        Assert.NotNull(reply.replyTo);
        Assert.Equal(originalMessageId, reply.replyTo.id);
        Assert.Equal("Original message", reply.replyTo.messageText);
        Assert.Null(original.replyTo);
    }

    [Fact]
    public async Task GetMessages_WithLongReplyTarget_ShortensPreview()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mglongpreview");
        long targetId = await CreateChannel(token, serverId, "general");
        long originalMessageId = await SendMessage(token, targetId, new string('a', 150));
        await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{targetId}/messages", token, new SendMessageRequest { messageText = "Reply", replyToID = originalMessageId }), TestContext.Current.CancellationToken);

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{targetId}/messages", token), TestContext.Current.CancellationToken);
        List<MessageResult>? result = await response.Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        MessageResult reply = result.Single(message => message.messageText == "Reply");
        Assert.NotNull(reply.replyTo);
        Assert.Equal(new string('a', 100) + "…", reply.replyTo.messageText);
    }

    [Fact]
    public async Task GetMessages_AfterReplyTargetDeleted_KeepsIsReply()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgdeletedreply");
        long targetId = await CreateChannel(token, serverId, "general");
        long originalMessageId = await SendMessage(token, targetId, "Original message");
        await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{targetId}/messages", token, new SendMessageRequest { messageText = "Reply", replyToID = originalMessageId }), TestContext.Current.CancellationToken);
        await client.SendAsync(CreateRequest(HttpMethod.Delete, $"/messages/{originalMessageId}", token), TestContext.Current.CancellationToken);

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{targetId}/messages", token), TestContext.Current.CancellationToken);
        List<MessageResult>? result = await response.Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        MessageResult reply = result.Single(message => message.messageText == "Reply");
        Assert.True(reply.isReply);
        Assert.Null(reply.replyToID);
        Assert.Null(reply.replyTo);
    }

    //SEND MESSAGE
    [Fact]
    public async Task GetMessages_WithMoreThanOnePage_ReturnsNewestFiftyThenOlderPage()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgpaging");
        long channelId = await CreateChannel(token, serverId, "general");
        List<long> sentIds = new List<long>();

        for (int messageNumber = 1; messageNumber <= 55; messageNumber++)
        {
            sentIds.Add(await SendMessage(token, channelId, $"Message {messageNumber}"));
        }

        //act
        List<MessageResult> firstPage = await GetMessages(token, channelId);
        List<MessageResult> secondPage = await GetJson<List<MessageResult>>($"/channels/{channelId}/messages?before={firstPage.Last().id}", token);

        //assert
        Assert.Equal(sentIds.AsEnumerable().Reverse().Take(50).ToList(), firstPage.Select(message => message.id).ToList());
        Assert.Equal(sentIds.AsEnumerable().Reverse().Skip(50).ToList(), secondPage.Select(message => message.id).ToList());
    }

    [Fact]
    public async Task SendMessage_AsMember_ReturnsOkWithMessage()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgsendmsg");
        long channelId = await CreateChannel(token, serverId, "general");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{channelId}/messages", token, new SendMessageRequest { messageText = "Hello world" }),TestContext.Current.CancellationToken);
        SendMessageResult? result = await response.Content.ReadFromJsonAsync<SendMessageResult>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.Equal("Hello world", result.messageText);
        Assert.Equal("mgsendmsg", result.senderUsername);
        Assert.True(result.id > 0);
        List<MessageResult> messages = await GetMessages(token, channelId);
        Assert.Equal(result.id, Assert.Single(messages).id);
    }

    [Fact]
    public async Task SendMessage_WithReplyTo_ReturnsOkWithReplyId()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgsendreply");
        long channelId = await CreateChannel(token, serverId, "general");
        long originalMessageId = await SendMessage(token, channelId, "Original message");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{channelId}/messages", token, new SendMessageRequest { messageText = "Reply", replyToID = originalMessageId }),TestContext.Current.CancellationToken);
        SendMessageResult? result = await response.Content.ReadFromJsonAsync<SendMessageResult>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.Equal(originalMessageId, result.replyToID);
    }

    [Fact]
    public async Task SendMessage_AsNonMember_ReturnsForbidden()
    {
        //arrange
        (string ownerToken, long serverId) = await CreateServerAndGetId("mgsendmsgowner");
        long channelId = await CreateChannel(ownerToken, serverId, "general");
        string nonMemberToken = await RegisterAndGetToken("mgsendmsgnonem", "mgsendmsgnonem@email.com");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{channelId}/messages", nonMemberToken, new SendMessageRequest { messageText = "Hello" }),TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await GetMessages(ownerToken, channelId));
    }

    [Fact]
    public async Task SendMessage_WithEmptyText_ReturnsBadRequest()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgsendmsgempty");
        long channelId = await CreateChannel(token, serverId, "general");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{channelId}/messages", token, new SendMessageRequest { messageText = "" }),TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SendMessage_WithNonExistentChannel_ReturnsNotFound()
    {
        //arrange
        string token = await RegisterAndGetToken("mgsendmsgnotf", "mgsendmsgnotf@email.com");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Post, "/channels/999999999/messages", token, new SendMessageRequest { messageText = "Hello" }),TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SendMessage_WithoutToken_ReturnsUnauthorized()
    {
        //act
        HttpResponseMessage response = await client.PostAsJsonAsync("/channels/1/messages",new SendMessageRequest { messageText = "Hello" }, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    //EDIT MESSAGE
    [Fact]
    public async Task SendMessage_StoresTextEncrypted()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgencrypted");
        long channelId = await CreateChannel(token, serverId, "general");

        //act
        long messageId = await SendMessage(token, channelId, "Secret plans");

        //assert
        Message storedMessage = await WithDatabase(async db => await db.Messages.SingleAsync(message => message.id == messageId, TestContext.Current.CancellationToken));
        Assert.NotEqual("Secret plans", storedMessage.messageText);
        Assert.DoesNotContain("Secret", storedMessage.messageText);
        Assert.StartsWith(EncryptionService.GCM_PREFIX, storedMessage.messageText);
        EncryptionService encryptionService = factory.Services.GetRequiredService<EncryptionService>();
        Assert.Equal("Secret plans", encryptionService.Decrypt(storedMessage.messageText, EncryptionService.ChannelMessageContext(storedMessage.channelID, storedMessage.sender)));
    }

    [Fact]
    public async Task GetMessages_WithGcmStoredMessage_ReturnsDecryptedMessageAndReplyPreview()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mggcmread");
        long channelId = await CreateChannel(token, serverId, "general");
        long originalMessageId = await SendMessage(token, channelId, "placeholder");
        await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{channelId}/messages", token, new SendMessageRequest { messageText = "Reply", replyToID = originalMessageId }), TestContext.Current.CancellationToken);
        await StoreGcmText(originalMessageId, "Stored with AES-GCM", message => EncryptionService.ChannelMessageContext(message.channelID, message.sender));

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{channelId}/messages", token), TestContext.Current.CancellationToken);
        List<MessageResult>? result = await response.Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.Equal("Stored with AES-GCM", result.Single(message => message.id == originalMessageId).messageText);
        MessageResult reply = result.Single(message => message.messageText == "Reply");
        Assert.NotNull(reply.replyTo);
        Assert.Equal("Stored with AES-GCM", reply.replyTo.messageText);
    }

    [Fact]
    public async Task GetMessages_WithMessageMovedFromAnotherChannel_ReturnsUnreadableTextAndOtherMessages()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mggcmmoved");
        long channelId = await CreateChannel(token, serverId, "general");
        long movedMessageId = await SendMessage(token, channelId, "placeholder");
        await SendMessage(token, channelId, "Still readable");
        await StoreGcmText(movedMessageId, "From another channel", message => EncryptionService.ChannelMessageContext(message.channelID + 1, message.sender));

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Get, $"/channels/{channelId}/messages", token), TestContext.Current.CancellationToken);
        List<MessageResult>? result = await response.Content.ReadFromJsonAsync<List<MessageResult>>(TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(result);
        Assert.Equal(EncryptionService.UNREADABLE_MESSAGE_TEXT, result.Single(message => message.id == movedMessageId).messageText);
        Assert.Contains(result, message => message.messageText == "Still readable");
    }

    [Fact]
    public async Task EditMessage_GcmStoredWithSameText_ReturnsUnprocessableEntity()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mggcmedit");
        long channelId = await CreateChannel(token, serverId, "general");
        long messageId = await SendMessage(token, channelId, "placeholder");
        await StoreGcmText(messageId, "Same text", message => EncryptionService.ChannelMessageContext(message.channelID, message.sender));

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Patch, $"/messages/{messageId}", token, new EditMessageRequest { messageText = "Same text" }), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    private async Task StoreGcmText(long messageId, string plainText, Func<Message, string> context)
    {
        EncryptionService encryptionService = factory.Services.GetRequiredService<EncryptionService>();

        await WithDatabase(async db =>
        {
            Message message = await db.Messages.SingleAsync(storedMessage => storedMessage.id == messageId, TestContext.Current.CancellationToken);
            message.messageText = encryptionService.Encrypt(plainText, context(message));
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
    }

    [Fact]
    public async Task EditMessage_AsSender_ReturnsNoContent()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgeditmsg");
        long channelId = await CreateChannel(token, serverId, "general");
        long messageId = await SendMessage(token, channelId, "Original text");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Patch, $"/messages/{messageId}", token, new EditMessageRequest { messageText = "Edited text" }),TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        MessageResult edited = Assert.Single(await GetMessages(token, channelId));
        Assert.Equal("Edited text", edited.messageText);
        Assert.True(edited.edited);
    }

    [Fact]
    public async Task EditMessage_AsNonSender_ReturnsForbidden()
    {
        //arrange
        (string ownerToken, string memberToken, long serverId) = await CreateServerWithMember("mgeditnonsndr", "mgeditnonsndrmem");
        long channelId = await CreateChannel(ownerToken, serverId, "general");
        long messageId = await SendMessage(ownerToken, channelId, "Owner's message");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Patch, $"/messages/{messageId}", memberToken, new EditMessageRequest { messageText = "Edited by someone else" }),TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        MessageResult unchanged = Assert.Single(await GetMessages(ownerToken, channelId));
        Assert.Equal("Owner's message", unchanged.messageText);
        Assert.False(unchanged.edited);
    }

    [Fact]
    public async Task EditMessage_WithEmptyText_ReturnsBadRequest()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgeditmsgEmpty");
        long channelId = await CreateChannel(token, serverId, "general");
        long messageId = await SendMessage(token, channelId, "Hello");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Patch, $"/messages/{messageId}", token, new EditMessageRequest { messageText = "" }),TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EditMessage_WithSameText_ReturnsUnprocessableEntity()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgeditmsgSame");
        long channelId = await CreateChannel(token, serverId, "general");
        long messageId = await SendMessage(token, channelId, "Hello");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Patch, $"/messages/{messageId}", token, new EditMessageRequest { messageText = "Hello" }),TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task EditMessage_WithNonExistentMessage_ReturnsNotFound()
    {
        //arrange
        string token = await RegisterAndGetToken("mgeditmsgnotf", "mgeditmsgnotf@email.com");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Patch, "/messages/999999999", token, new EditMessageRequest { messageText = "Edited text" }),TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task EditMessage_WithoutToken_ReturnsUnauthorized()
    {
        //act
        HttpResponseMessage response = await client.PatchAsJsonAsync("/messages/1",new EditMessageRequest { messageText = "Edited" }, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    //DELETE MESSAGE
    [Fact]
    public async Task DeleteMessage_AsSender_ReturnsNoContent()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("mgdelmsg");
        long channelId = await CreateChannel(token, serverId, "general");
        long messageId = await SendMessage(token, channelId, "Hello");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Delete, $"/messages/{messageId}", token), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await GetMessages(token, channelId));
    }

    [Fact]
    public async Task DeleteMessage_AsServerOwner_ReturnsNoContent()
    {
        //arrange
        (string ownerToken, string memberToken, long serverId) = await CreateServerWithMember("mgdelasowner", "mgdelasownermem");
        long channelId = await CreateChannel(ownerToken, serverId, "general");
        long messageId = await SendMessage(memberToken, channelId, "Member's message");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Delete, $"/messages/{messageId}", ownerToken), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await GetMessages(ownerToken, channelId));
    }

    [Fact]
    public async Task DeleteMessage_AsNonSenderNonOwner_ReturnsForbidden()
    {
        //arrange
        (string ownerToken, string memberToken, long serverId) = await CreateServerWithMember("mgdelnonsndr", "mgdelnonsndrmem");
        long channelId = await CreateChannel(ownerToken, serverId, "general");
        long messageId = await SendMessage(ownerToken, channelId, "Owner's message");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Delete, $"/messages/{messageId}", memberToken), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Single(await GetMessages(ownerToken, channelId));
    }

    [Fact]
    public async Task DeleteMessage_WithNonExistentMessage_ReturnsNotFound()
    {
        //arrange
        string token = await RegisterAndGetToken("mgdelmsgnotf", "mgdelmsgnotf@email.com");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Delete, "/messages/999999999", token), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteMessage_WithoutToken_ReturnsUnauthorized()
    {
        //act
        HttpResponseMessage response = await client.DeleteAsync("/messages/1", TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    //READ STATE
    [Fact]
    public async Task UpdateChannelReadState_AsMember_ClearsUnread()
    {
        //arrange
        (string ownerToken, string memberToken, long serverId) = await CreateServerWithMember("rschreadown", "rschreadmem");
        long channelId = await CreateChannel(ownerToken, serverId, "general");
        long messageId = await SendMessage(ownerToken, channelId, "hello");
        bool unreadBefore = await ChannelHasUnread(memberToken, serverId, channelId);

        //act
        HttpResponseMessage response = await MarkChannelRead(memberToken, channelId, messageId);
        bool unreadAfter = await ChannelHasUnread(memberToken, serverId, channelId);

        //assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(unreadBefore);
        Assert.False(unreadAfter);
    }

    [Fact]
    public async Task UpdateChannelReadState_WithOlderMessage_DoesNotMoveBackwards()
    {
        //arrange
        (string ownerToken, string memberToken, long serverId) = await CreateServerWithMember("rscholdown", "rscholdmem");
        long channelId = await CreateChannel(ownerToken, serverId, "general");
        long firstMessageId = await SendMessage(ownerToken, channelId, "first");
        long secondMessageId = await SendMessage(ownerToken, channelId, "second");
        await MarkChannelRead(memberToken, channelId, secondMessageId);

        //act
        HttpResponseMessage response = await MarkChannelRead(memberToken, channelId, firstMessageId);
        bool hasUnread = await ChannelHasUnread(memberToken, serverId, channelId);

        //assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(hasUnread);
    }

    [Fact]
    public async Task UpdateChannelReadState_WithMessageFromAnotherChannel_ReturnsBadRequest()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("rschother");
        long channelId = await CreateChannel(token, serverId, "general");
        long otherChannelId = await CreateChannel(token, serverId, "other");
        long otherMessageId = await SendMessage(token, otherChannelId, "wrong channel");

        //act
        HttpResponseMessage response = await MarkChannelRead(token, channelId, otherMessageId);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateChannelReadState_AsNonMember_ReturnsForbidden()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("rschnonmown");
        long channelId = await CreateChannel(token, serverId, "general");
        long messageId = await SendMessage(token, channelId, "hello");
        string nonMemberToken = await RegisterAndGetToken("rschnonmem", "rschnonmem@email.com");

        //act
        HttpResponseMessage response = await MarkChannelRead(nonMemberToken, channelId, messageId);

        //assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateChannelReadState_WithNonExistentChannel_ReturnsNotFound()
    {
        //arrange
        string token = await RegisterAndGetToken("rschnotf", "rschnotf@email.com");

        //act
        HttpResponseMessage response = await MarkChannelRead(token, 999999999, 1);

        //assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateChannelReadState_WithoutToken_ReturnsUnauthorized()
    {
        //act
        HttpResponseMessage response = await client.PutAsJsonAsync("/channels/1/read-state", new UpdateReadStateRequest { lastReadMessageID = 1 }, TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SendMessage_OwnMessage_DoesNotMarkChannelUnread()
    {
        //arrange
        (string ownerToken, string memberToken, long serverId) = await CreateServerWithMember("rschownown", "rschownmem");
        long channelId = await CreateChannel(ownerToken, serverId, "general");

        //act
        await SendMessage(ownerToken, channelId, "hello");
        bool senderUnread = await ChannelHasUnread(ownerToken, serverId, channelId);
        bool memberUnread = await ChannelHasUnread(memberToken, serverId, channelId);

        //assert
        Assert.False(senderUnread);
        Assert.True(memberUnread);
    }

    [Fact]
    public async Task GetServers_WithUnreadChannel_ReturnsHasUnread()
    {
        //arrange
        (string ownerToken, string memberToken, long serverId) = await CreateServerWithMember("rssvunrown", "rssvunrmem");
        long channelId = await CreateChannel(ownerToken, serverId, "general");
        long messageId = await SendMessage(ownerToken, channelId, "hello");

        //act
        HttpResponseMessage beforeResponse = await client.SendAsync(CreateRequest(HttpMethod.Get, "/servers", memberToken), TestContext.Current.CancellationToken);
        List<ServerResult>? before = await beforeResponse.Content.ReadFromJsonAsync<List<ServerResult>>(TestContext.Current.CancellationToken);
        await MarkChannelRead(memberToken, channelId, messageId);
        HttpResponseMessage afterResponse = await client.SendAsync(CreateRequest(HttpMethod.Get, "/servers", memberToken), TestContext.Current.CancellationToken);
        List<ServerResult>? after = await afterResponse.Content.ReadFromJsonAsync<List<ServerResult>>(TestContext.Current.CancellationToken);

        //assert
        Assert.True(before!.Single(server => server.serverID == serverId).hasUnread);
        Assert.False(after!.Single(server => server.serverID == serverId).hasUnread);
    }

    //LIMITS
    [Fact]
    public async Task SendMessage_AtMaxLength_ReturnsOk()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("lmsendmax");
        long channelId = await CreateChannel(token, serverId, "general");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{channelId}/messages", token, new SendMessageRequest { messageText = new string('a', 2000) }), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SendMessage_OverMaxLength_ReturnsBadRequest()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("lmsendover");
        long channelId = await CreateChannel(token, serverId, "general");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Post, $"/channels/{channelId}/messages", token, new SendMessageRequest { messageText = new string('a', 2001) }), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EditMessage_OverMaxLength_ReturnsBadRequest()
    {
        //arrange
        (string token, long serverId) = await CreateServerAndGetId("lmeditover");
        long channelId = await CreateChannel(token, serverId, "general");
        long messageId = await SendMessage(token, channelId, "hello");

        //act
        HttpResponseMessage response = await client.SendAsync(CreateRequest(HttpMethod.Patch, $"/messages/{messageId}", token, new EditMessageRequest { messageText = new string('a', 2001) }), TestContext.Current.CancellationToken);

        //assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
