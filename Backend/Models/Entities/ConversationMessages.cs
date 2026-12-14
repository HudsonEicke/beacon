using System.ComponentModel.DataAnnotations.Schema;

namespace Messaging_App.Models.Entities;

[Table("conversationmessages")]
public class ConversationMessage
{
    public long id { get; set; }

    [Column("conversationid")]
    public long conversationID { get; set; }

    [Column("messagetext")]
    public string messageText { get; set; } = string.Empty;

    [Column("sender")]
    public long sender { get; set; }

    [Column("timesent")]
    public DateTimeOffset timeSent { get; set; }

    [Column("edited")]
    public bool edited { get; set; }

    [Column("isreply")]
    public bool isReply { get; set; }

    [Column("replytoid")]
    public long? replyToID { get; set; } = null;
}
