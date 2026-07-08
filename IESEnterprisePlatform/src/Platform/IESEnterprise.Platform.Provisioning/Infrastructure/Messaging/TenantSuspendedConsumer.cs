using IESEnterprise.Platform.Provisioning.Domain.DomainEvents;
using MassTransit;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Messaging;

/// <summary>
/// Reacts to TenantSuspended by scheduling a real MassTransit delayed message,
/// 30 days out, rather than polling — uses the RabbitMQ delayed-exchange plugin
/// (confirmed enabled: rabbitmq_delayed_message_exchange, [E*] in
/// `rabbitmq-plugins list`), registered via UseDelayedExchangeMessageScheduler()
/// in Api/Program.cs's AddMassTransit() block.
///
/// ASSUMPTION FLAGGED (RESOLVED): TenantSuspended's actual shape, confirmed
/// against TenantEvents.cs — TenantSuspended(TenantId TenantId, string
/// TenantSlug, string Reason, DateTimeOffset OccurredAt). TenantId is the
/// strongly-typed Provisioning TenantId VO, not a raw Guid — .Value below
/// extracts the Guid for ArchiveTenantAfterGracePeriod's wire contract.
/// </summary>
public sealed class TenantSuspendedConsumer(IMessageScheduler scheduler) : IConsumer<TenantSuspended>
{
    private static readonly TimeSpan SuspensionGracePeriod = TimeSpan.FromDays(30);

    public async Task Consume(ConsumeContext<TenantSuspended> context)
    {
        var message = context.Message;

        await scheduler.SchedulePublish(
                                        DateTime.UtcNow.Add(SuspensionGracePeriod),         
                                        new ArchiveTenantAfterGracePeriod(
                                            message.TenantId.Value,
                                            message.TenantSlug,
                                            DateTimeOffset.UtcNow),     
                                        context.CancellationToken);
    }
}

/// <summary>
/// Delayed message published by TenantSuspendedConsumer, consumed 30 days later
/// by ArchiveTenantAfterGracePeriodConsumer. SuspendedAt is carried through so
/// the consumer can log how long ago suspension actually happened, independent
/// of any clock skew between scheduling and delivery.
/// </summary>
public sealed record ArchiveTenantAfterGracePeriod(
    Guid TenantId,
    string TenantSlug,
    DateTimeOffset SuspendedAt);