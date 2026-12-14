using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Messaging_App.Data;
using Messaging_App.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Messaging_App.Hubs;

namespace Messaging_App.Controllers;

[Authorize]
[ApiController]
[Route("conversation-messages")]
public class ConversationMessageController : ModifiedControllerBase
{
    private readonly MessagingAppContext db;
    private readonly EncryptionService encryptionService;
    private readonly IHubContext<ChatHub> hubContext;

    public ConversationMessageController(MessagingAppContext db, EncryptionService encryptionService, IHubContext<ChatHub> hubContext)
    {
        this.db = db;
        this.encryptionService = encryptionService;
        this.hubContext = hubContext;
    }

    [HttpPatch("{id:long}")]
    public async Task<IActionResult> EditMessage(long id, EditMessageRequest editMessageRequest)
    {
        if(string.IsNullOrWhiteSpace(editMessageRequest.messageText))
        {
            return BadRequest("Invalid message text");
        }

        long? userId = GetUserId();

        if(userId == null)
        {
            return Unauthorized();
        }

        ConversationMessage? foundMessage = await db.ConversationMessages.FirstOrDefaultAsync(message => message.id == id);

        if(foundMessage == null)
        {
            return NotFound();
        }

        if(foundMessage.sender != userId)
        {
            return Forbid();
        }

        //checks if the message is the same already
        if(encryptionService.Decrypt(foundMessage.messageText, EncryptionService.ConversationMessageContext(foundMessage.conversationID, foundMessage.sender)) == editMessageRequest.messageText)
        {
            return UnprocessableEntity("Message text is the same as the current message");
        }

        //encrypts the message before storing in database
        foundMessage.messageText = encryptionService.Encrypt(editMessageRequest.messageText, EncryptionService.ConversationMessageContext(foundMessage.conversationID, foundMessage.sender));
        foundMessage.edited = true;

        await db.SaveChangesAsync();

        await hubContext.Clients.Group($"conversation_{foundMessage.conversationID}").SendAsync("ConversationMessageEdited", foundMessage.conversationID, foundMessage.id, editMessageRequest.messageText);

        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> DeleteMessage(long id)
    {
        long? userId = GetUserId();

        if(userId == null)
        {
            return Unauthorized();
        }

        ConversationMessage? foundMessage = await db.ConversationMessages.FirstOrDefaultAsync(message => message.id == id);

        if(foundMessage == null)
        {
            return NotFound();
        }

        Conversation? foundConversation = await db.Conversations.AsNoTracking().FirstOrDefaultAsync(conversation => conversation.id == foundMessage.conversationID);

        if(foundConversation == null)
        {
            return NotFound();
        }

        //checks if deleter is not sender or conversation owner
        if(foundMessage.sender != userId && foundConversation.ownerID != userId)
        {
            return Forbid();
        }
        
        db.ConversationMessages.Remove(foundMessage);

        await db.SaveChangesAsync();

        await hubContext.Clients.Group($"conversation_{foundMessage.conversationID}").SendAsync("ConversationMessageDeleted", foundMessage.conversationID, foundMessage.id);

        return NoContent();
    }
}
