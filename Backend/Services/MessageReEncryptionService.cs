using Messaging_App.Data;
using Microsoft.EntityFrameworkCore;

namespace Messaging_App.Services;

//runs once at startup, re-encrypting messages stored with AES-CBC before 0.2.0 with AES-GCM; once they're all converted
//it finds nothing. Messages stay readable throughout, since EncryptionService reads both formats
public class MessageReEncryptionService : BackgroundService
{
    private const int BATCH_SIZE = 500;

    private readonly IServiceScopeFactory scopeFactory;
    private readonly EncryptionService encryptionService;
    private readonly ILogger<MessageReEncryptionService> logger;

    public MessageReEncryptionService(IServiceScopeFactory scopeFactory, EncryptionService encryptionService, ILogger<MessageReEncryptionService> logger)
    {
        this.scopeFactory = scopeFactory;
        this.encryptionService = encryptionService;
        this.logger = logger;
    }

    private record StoredMessage(long id, string messageText, string context);

    private record ReEncryptionCounts(int converted, int unreadable, int changedDuringRun);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return RunReEncryption(stoppingToken);
    }

    //internal so tests can run a pass directly
    internal async Task RunReEncryption(CancellationToken stoppingToken)
    {
        try
        {
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            MessagingAppContext db = scope.ServiceProvider.GetRequiredService<MessagingAppContext>();

            ReEncryptionCounts channelCounts = await ReEncryptTable(
                "messages",
                lastId => db.Messages.AsNoTracking().Where(message => message.id > lastId && !message.messageText.StartsWith(EncryptionService.GCM_PREFIX)).OrderBy(message => message.id).Take(BATCH_SIZE).Select(message => new StoredMessage(message.id, message.messageText, EncryptionService.ChannelMessageContext(message.channelID, message.sender))).ToListAsync(stoppingToken),
                (storedMessage, newText) => ReplaceChannelMessageText(db, storedMessage.id, storedMessage.messageText, newText, stoppingToken));

            ReEncryptionCounts conversationCounts = await ReEncryptTable(
                "conversationmessages",
                lastId => db.ConversationMessages.AsNoTracking().Where(message => message.id > lastId && !message.messageText.StartsWith(EncryptionService.GCM_PREFIX)).OrderBy(message => message.id).Take(BATCH_SIZE).Select(message => new StoredMessage(message.id, message.messageText, EncryptionService.ConversationMessageContext(message.conversationID, message.sender))).ToListAsync(stoppingToken),
                (storedMessage, newText) => ReplaceConversationMessageText(db, storedMessage.id, storedMessage.messageText, newText, stoppingToken));

            int converted = channelCounts.converted + conversationCounts.converted;
            int unreadable = channelCounts.unreadable + conversationCounts.unreadable;
            int changedDuringRun = channelCounts.changedDuringRun + conversationCounts.changedDuringRun;

            if(converted + unreadable + changedDuringRun > 0)
            {
                logger.LogInformation("Message re-encryption converted {Converted} messages to AES-GCM, left {Unreadable} it couldn't decrypt as they were, and skipped {ChangedDuringRun} that changed during the run", converted, unreadable, changedDuringRun);
            }
        }
        //an unhandled exception here would stop the whole app, so a failed run is logged and tried again at the next startup
        catch(Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Message re-encryption failed; it will run again when the API next starts");
        }
    }

    //batches go by id, so a message that's left as it is isn't read again in the same run
    private async Task<ReEncryptionCounts> ReEncryptTable(string tableName, Func<long, Task<List<StoredMessage>>> loadBatchAfter, Func<StoredMessage, string, Task<int>> replaceText)
    {
        int converted = 0;
        int unreadable = 0;
        int changedDuringRun = 0;
        long lastId = 0;

        List<StoredMessage> batch = await loadBatchAfter(lastId);

        while(batch.Count > 0)
        {
            foreach(StoredMessage storedMessage in batch)
            {
                if(!encryptionService.TryDecrypt(storedMessage.messageText, storedMessage.context, out string plainText))
                {
                    logger.LogWarning("Left message {MessageId} in {Table} as it was, since it couldn't be decrypted", storedMessage.id, tableName);
                    unreadable++;
                    continue;
                }

                int updatedRows = await replaceText(storedMessage, encryptionService.Encrypt(plainText, storedMessage.context));

                if(updatedRows == 1)
                {
                    converted++;
                }
                else
                {
                    changedDuringRun++;
                }
            }

            lastId = batch[^1].id;
            batch = await loadBatchAfter(lastId);
        }

        return new ReEncryptionCounts(converted, unreadable, changedDuringRun);
    }

    //only replaces text that hasn't changed since it was read, so an edit made during the run is never overwritten
    internal static Task<int> ReplaceChannelMessageText(MessagingAppContext db, long messageId, string expectedText, string newText, CancellationToken cancellationToken)
    {
        return db.Messages.Where(message => message.id == messageId && message.messageText == expectedText).ExecuteUpdateAsync(setters => setters.SetProperty(message => message.messageText, newText), cancellationToken);
    }

    internal static Task<int> ReplaceConversationMessageText(MessagingAppContext db, long messageId, string expectedText, string newText, CancellationToken cancellationToken)
    {
        return db.ConversationMessages.Where(message => message.id == messageId && message.messageText == expectedText).ExecuteUpdateAsync(setters => setters.SetProperty(message => message.messageText, newText), cancellationToken);
    }
}
