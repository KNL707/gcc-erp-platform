using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MassTransit;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Outbox;

/// <summary>
/// Publishes domain events to MassTransit after EF Core SaveChanges.
/// Implements ADR-005 Transactional Outbox pattern (Phase 1: direct publish post-commit).
///
/// This is SecurityAndAccess's own copy of the pattern already used by
/// Platform.Provisioning (see that context's IOutboxDispatcher doc comment) —
/// each bounded context owns its own dispatcher per rule 5.14; this is not a
/// shared cross-context type (that would violate ADR-004).
///
/// Root-cause note: SecurityAndAccess had NO dispatcher of any kind before this
/// file — SqlServerUserRepository.AddAsync called user.ClearDomainEvents()
/// immediately after SaveChangesAsync with nothing dispatched in between, so
/// UserCreated (and every other SecurityAndAccess domain event: UserDeactivated,
/// UserPasswordChanged, RoleAssignedToUser, DataAccessPolicyAssignedToUser, etc.)
/// was silently discarded on every occurrence. This is the exact same gap
/// Provisioning's own IOutboxDispatcher comment describes having had for Tenant
/// before it was fixed there — SecurityAndAccess simply never received the same
/// fix. Confirmed via direct inspection of SecurityExtensions.cs (no dispatcher
/// registration existed) and SqlServerSecurityRepositories.cs (no dispatcher
/// constructor dependency on any of the three repositories in that file).
/// </summary>
public interface IOutboxDispatcher
{
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken ct = default);
}

public sealed class MassTransitOutboxDispatcher(IBus bus) : IOutboxDispatcher
{
    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken ct = default)
    {
        foreach (var domainEvent in domainEvents)
            await bus.Publish(domainEvent, domainEvent.GetType(), ct);   // ← use runtime type
    }
}