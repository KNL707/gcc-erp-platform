// Previous version called bus.Publish() directly, AFTER SaveChangesAsync had
// already committed. If the process died in that gap, the event vanished —
// permanently, with no record it ever existed.
//
// This version writes a durable CampaignOutboxMessage row, but the row is
// added to the SAME DbContext instance that the repository's AddAsync/
// UpdateAsync is about to call SaveChangesAsync on. Per rule 5.8, the
// repository call sequence is:
//
//     db.Set<T>().Add(entity);
//     await SaveChangesAsync(ct);          // <-- BUT outbox rows must be
//     await dispatcher.DispatchAsync(...); //     added BEFORE this point
//
// THIS IS THE KEY CHANGE REQUIRED IN EVERY REPOSITORY'S AddAsync/UpdateAsync
// (see wiring note at the bottom of this file) — DispatchAsync must now run
// BEFORE SaveChangesAsync, not after, because it stages an EF entity rather
// than performing an I/O side effect. Once staged, the SAME SaveChangesAsync
// call commits both the aggregate row and the outbox row in one DB
// transaction — true atomicity, not "publish and hope."
//
// A separate background worker (CampaignOutboxPublisher, new file) then
// reads ProcessedAt IS NULL rows and delivers them via IBus.Publish(),
// marking each processed only after a successful publish. If the worker
// crashes mid-delivery, the row is simply re-read and re-published next
// cycle — at-least-once delivery, with idempotency required on the consumer
// side (WorkflowStepExecutor and the CRM Lead consumer must tolerate
// duplicate messages — see idempotency note below).

using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using System.Text.Json;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;

public sealed class CampaignOutboxDispatcher(MarketingDbContext db)
{
    // Whitelist of domain events that cross context boundaries or trigger
    // background execution. Everything else (e.g. CampaignSegmentCreated)
    // is intentionally NOT persisted to the outbox — it has no external
    // consumer and would just be dead rows.
    private static readonly HashSet<Type> DispatchableEventTypes =
    [
        typeof(CampaignResponseRecorded),
        typeof(EnrollmentStepAdvanced)
    ];

    /// <summary>
    /// STAGES outbox rows on the current DbContext. Does NOT call
    /// SaveChangesAsync — the caller (repository AddAsync/UpdateAsync) must
    /// call this BEFORE its own SaveChangesAsync so both the aggregate and
    /// the outbox row commit in the same transaction.
    /// </summary>
    public void Stage(IReadOnlyList<IDomainEvent> domainEvents)
    {
        foreach (var domainEvent in domainEvents)
        {
            var type = domainEvent.GetType();
            if (!DispatchableEventTypes.Contains(type)) continue;

            var occurredAt = ExtractOccurredAt(domainEvent);
            var payload = JsonSerializer.Serialize(domainEvent, type);
            var tenantId = ExtractTenantId(domainEvent);

            var message = CampaignOutboxMessage.Create(
                tenantId, type.AssemblyQualifiedName ?? type.FullName!, payload, occurredAt);

            db.CampaignOutboxMessages.Add(message);
        }
    }

    private static DateTimeOffset ExtractOccurredAt(IDomainEvent domainEvent) => domainEvent switch
    {
        CampaignResponseRecorded e => e.OccurredAt,
        EnrollmentStepAdvanced e => e.OccurredAt,
        _ => DateTimeOffset.UtcNow
    };

    private static Guid ExtractTenantId(IDomainEvent domainEvent) => domainEvent switch
    {
        CampaignResponseRecorded e => e.TenantId,
        EnrollmentStepAdvanced e => e.TenantId,
        _ => Guid.Empty
    };
}

// ===========================================================================
// REQUIRED WIRING CHANGE — every repository AddAsync/UpdateAsync that
// previously called the old DispatchAsync AFTER SaveChangesAsync must be
// updated to call Stage() BEFORE SaveChangesAsync instead:
//
// OLD (rule 5.8 as originally documented):
//     await db.Set<T>().AddAsync(entity, ct);
//     await db.SaveChangesAsync(ct);
//     await dispatcher.DispatchAsync(entity.DomainEvents, ct);   // I/O after save
//     entity.ClearDomainEvents();
//
// NEW (atomic outbox pattern):
//     await db.Set<T>().AddAsync(entity, ct);
//     dispatcher.Stage(entity.DomainEvents);        // stage BEFORE save
//     await db.SaveChangesAsync(ct);                // ONE transaction, both rows
//     entity.ClearDomainEvents();
//
// Apply this change in:
//   - SqlServerCampaignResponseRepository.AddAsync
//   - SqlServerCampaignEnrollmentRepository.AddAsync AND UpdateAsync
//     (UpdateAsync matters because AdvanceStep() raises EnrollmentStepAdvanced
//      on subsequent steps, not just the first one via Create())
//
// CampaignManagementExtensions.cs registration changes from Scoped (no
// change needed — still scoped) but the constructor now takes
// MarketingDbContext instead of IBus — update the DI registration if it
// explicitly listed constructor dependencies (it shouldn't, AddScoped<T>
// resolves them automatically).
// ===========================================================================