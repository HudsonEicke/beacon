namespace Messaging_App.Models.DTOs.Messages;

public class MessageResult
{
    public long id { get; set; }
    public string messageText { get; set; } = string.Empty;
    public string senderUsername { get; set; } = string.Empty;
    public string senderDisplayName { get; set; } = string.Empty;
    public string senderProfileImageUrl { get; set; } = string.Empty;
    public DateTimeOffset timeSent { get; set; }
    public bool edited { get; set; }
    public bool isReply { get; set; }
    public long? replyToID { get; set; } = null;
    public MessageReplyPreview? replyTo { get; set; } = null;
}
