using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FinTrack.Infrastructure.Messaging;

public sealed class SignOutboxMessages(MessageIntegrity integrity) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Sign(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Sign(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Sign(DbContext? context)
    {
        if (context is null)
            return;

        foreach (var entry in context.ChangeTracker.Entries<OutboxMessage>().Where(entry => entry.State == EntityState.Added))
        {
            var message = entry.Entity;
            message.Signature = integrity.SignMessage(message.Id, message.EventType, message.CorrelationId,
                Encoding.UTF8.GetBytes(message.Payload), message.UserId);
        }
    }
}
