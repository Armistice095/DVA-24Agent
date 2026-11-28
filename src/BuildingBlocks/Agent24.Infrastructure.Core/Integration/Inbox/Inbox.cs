using Microsoft.EntityFrameworkCore;

namespace Agent24.Infrastructure.Core.Integration.Inbox;

public enum InboxResult
{
    Processed,
    Duplicate,
}

/// <summary>
/// Idempotence côté consommateur. La trace du message est insérée en premier, dans la même transaction
/// que le traitement : un doublon concurrent attend sur la clé primaire, puis est ignoré si le premier
/// traitement réussit, ou le remplace s'il échoue.
/// </summary>
internal static class InboxGuard
{
    public static async Task<InboxResult> ExecuteOnceAsync(
        ModuleDbContext dbContext,
        string consumer,
        Guid messageId,
        Guid tenantId,
        Func<CancellationToken, Task> handle,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var inserted = await dbContext.Database.ExecuteSqlRawAsync(
            InsertSql(dbContext.Schema),
            new object[] { consumer, messageId, tenantId },
            cancellationToken);

        if (inserted == 0)
        {
            return InboxResult.Duplicate;
        }

        await handle(cancellationToken);

        // Filet de sécurité : persiste ce que le handler n'aurait pas encore enregistré.
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return InboxResult.Processed;
    }

    private static string InsertSql(string schema) =>
        "INSERT INTO " + Persistence.TenantRowLevelSecurity.Quote(schema) + ".inbox_messages "
        + "(consumer, message_id, tenant_id) VALUES ({0}, {1}, {2}) "
        + "ON CONFLICT (consumer, message_id) DO NOTHING";
}
