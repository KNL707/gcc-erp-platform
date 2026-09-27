using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.ActivityLog.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerWhatsAppUnmatchedMessageRepository(ActivityLogDbContext db)
    : IWhatsAppUnmatchedMessageRepository
{
    public async Task AddAsync(WhatsAppUnmatchedMessage message, CancellationToken ct = default)
    {
        await db.WhatsAppUnmatchedMessages.AddAsync(message, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<WhatsAppUnmatchedMessage?> FindByIdAsync(
        WhatsAppUnmatchedMessageId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.WhatsAppUnmatchedMessages
            .FirstOrDefaultAsync(m => m.Id == id && m.TenantId == tenantId, ct);
    }

    public async Task<IReadOnlyList<WhatsAppUnmatchedMessage>> GetPendingAsync(
        TenantId tenantId, CancellationToken ct = default)
    {
        return await db.WhatsAppUnmatchedMessages
            .Where(m => m.TenantId == tenantId
                     && !m.IsResolved
                     && !m.IsDismissed)
            .OrderByDescending(m => m.ReceivedAt)
            .ToListAsync(ct);
    }

    public async Task UpdateAsync(WhatsAppUnmatchedMessage message, CancellationToken ct = default)
    {
        db.WhatsAppUnmatchedMessages.Update(message);
        await db.SaveChangesAsync(ct);
    }
}