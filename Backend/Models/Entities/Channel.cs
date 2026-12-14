using System.ComponentModel.DataAnnotations.Schema;

namespace Messaging_App.Models.Entities;

[Table("channels")]
public class Channel
{
    public long id { get; set; }

    [Column("serverid")]
    public long serverID { get; set; }

    [Column("channelname")]
    public string channelName { get; set; } = string.Empty;

    [Column("channelorder")]
    public int channelOrder { get; set; }
}
