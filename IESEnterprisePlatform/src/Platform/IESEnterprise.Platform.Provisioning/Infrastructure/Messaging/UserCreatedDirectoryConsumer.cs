using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ReadModels;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Messaging;

/// <summary>
/// 🔴 SCAFFOLDING ONLY — DO NOT REGISTER IN DI YET.
/// R0 could not confirm whether SecurityAndAccess raises any user-creation
/// domain event today (open question (d) from R0). IConsumer&lt;UserCreated&gt;
/// below is a placeholder type that does not exist in the codebase.
/// Before this can be real:
///   1. Confirm the event's existence + exact shape against User.cs /
///      CreateUserHandler.cs.
///   2. If it doesn't exist yet, it needs adding to SecurityAndAccess — and per
///      prior sprints (EnterpriseStructure's events were "internal only in
///      Phase 1"), it likely needs NEW cross-context Outbox wiring (ADR-005),
///      not just a new consumer for an existing message.
/// </summary>
internal sealed class UserCreatedDirectoryConsumer(
    ITenantUserDirectoryRepository directoryRepository,
    ITenantRepository tenantRepository) : IConsumer<UserCreated>
{
    public async Task Consume(ConsumeContext<UserCreated> context)
    {
        var msg = context.Message;

        if (await directoryRepository.ExistsAsync(msg.Email, msg.TenantId, context.CancellationToken))
            return; // idempotency — outbox redelivery is expected, not exceptional

        var tenant = await tenantRepository.FindByIdAsync(new TenantId(msg.TenantId), context.CancellationToken);
        if (tenant is null) return; // defensive only

        await directoryRepository.AddAsync(
            TenantUserDirectoryEntry.Create(msg.Email, msg.TenantId, tenant.Slug.Value),
            context.CancellationToken);
    }
}