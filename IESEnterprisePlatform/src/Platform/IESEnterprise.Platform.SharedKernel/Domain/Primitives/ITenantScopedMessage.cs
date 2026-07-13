namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Marks a MassTransit message (domain event or command) as carrying tenant
/// identity, so TenantContextConsumeFilter&lt;T&gt; (Platform.Multitenancy) can
/// resolve ITenantContext for the consumer's DI scope before the consumer runs.
///
/// Session 1.5 (RLS_Standard_Pool_Plan_Tenancy_v2.md) — Decision #6, Option A.
/// Chosen over a reflection-based filter to match this codebase's existing
/// marker-interface convention (ICommand, IQuery, ISystemCommand all follow
/// this same pattern) rather than introducing reflection as the odd one out.
///
/// Implement this on any event/command dispatched via MassTransit that touches
/// a tenant-scoped bounded-context DbContext. Platform-lifecycle messages
/// (TenantSubmittedForApproval, TenantSuspended, etc.) do NOT implement this —
/// they operate on platform.Tenants directly and have no tenant-scoped data to
/// resolve context for.
/// </summary>
public interface ITenantScopedMessage
{
    /// <summary>The tenant this message's data belongs to.</summary>
    Guid TenantId { get; }
}