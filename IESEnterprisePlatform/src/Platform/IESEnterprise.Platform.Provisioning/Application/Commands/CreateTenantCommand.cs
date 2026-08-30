using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;


namespace IESEnterprise.Platform.Provisioning.Application.Commands;

/// <summary>
/// Creates a new Tenant and initiates the provisioning workflow.
/// Called by the OpsPortal when a new customer contract is signed.
///
/// The command is caller-agnostic — the same command is used whether
/// triggered by the ops team, a payment webhook, or a sales CRM integration.
/// ADR-002: Self-service upgrade path preserved.
///
/// Session 4 addition: HostingRegion and CustomDomain are optional and additive.
/// Omitting them preserves exact prior behaviour — every existing caller compiles
/// and runs unchanged.
/// </summary>
[Permission("Tenant:Provision")]
public sealed record CreateTenantCommand(
    string Slug,
    string CompanyName,
    string OwnerEmail,
    string TierCode,
    string TemplateCode,
    IReadOnlyList<string> EnabledModules,
    // Session 4 — Infrastructure wizard step (both optional, additive-only)
    HostingRegion? HostingRegion = null,
    string? CustomDomain = null) : ICommand<CreateTenantResult>;

/// <summary>Result returned after successful Tenant creation.</summary>
public sealed record CreateTenantResult(
    Guid TenantId,
    string Slug,
    string Status);

/// <summary>
/// Handles the CreateTenantCommand.
/// Creates the Tenant aggregate and persists it in Provisioning status.
/// The actual database provisioning (schema creation, migrations) is
/// handled by the ProvisioningJob background service triggered by
/// the TenantProvisioned domain event.
/// </summary>
internal sealed class CreateTenantHandler(
    ITenantRepository tenantRepository) : ICommandHandler<CreateTenantCommand, CreateTenantResult>
{
    public async Task<CreateTenantResult> Handle(
        CreateTenantCommand command,
        CancellationToken cancellationToken)
    {
        var slug = new TenantSlug(command.Slug);

        // Enforce slug uniqueness
        if (await tenantRepository.SlugExistsAsync(slug, cancellationToken))
            throw new TenantSlugAlreadyExistsException(command.Slug);

        var tier = command.TierCode.ToUpperInvariant() switch
        {
            "ISOLATED" => TenantTier.Isolated,
            "STANDARD" => TenantTier.Standard,
            _ => throw new ArgumentException(
                $"Unknown TierCode '{command.TierCode}'. Valid values: Isolated, Standard.")
        };

        var template = TenantTemplate.FromCode(command.TemplateCode);

        var tenant = Tenant.Create(
            slug,
            command.CompanyName,
            command.OwnerEmail,
            tier,
            template,
            command.EnabledModules);

        // Session 4 — Infrastructure step. These are the same event-free setters
        // introduced additively in Session 1 (SetHostingRegion / SetCustomDomain) —
        // no new domain events, no change to the ProvisioningStatus workflow.
        if (command.HostingRegion is not null)
            tenant.SetHostingRegion(command.HostingRegion.Value);

        if (!string.IsNullOrWhiteSpace(command.CustomDomain))
            tenant.SetCustomDomain(new CustomDomain(command.CustomDomain));

        await tenantRepository.AddAsync(tenant, cancellationToken);

        return new CreateTenantResult(
            tenant.Id.Value,
            tenant.Slug.Value,
            tenant.Status.ToString());
    }
}

public sealed record SubmitAccessRequestCommand(string FullName, string Email, string CompanyName, string? Message)
    : IRequest<Guid>;

internal sealed class SubmitAccessRequestHandler(IAccessRequestRepository repo) : IRequestHandler<SubmitAccessRequestCommand, Guid>
{
    public async Task<Guid> Handle(SubmitAccessRequestCommand cmd, CancellationToken ct)
    {
        var request = AccessRequest.Submit(cmd.FullName, cmd.Email, cmd.CompanyName, cmd.Message);
        await repo.AddAsync(request, ct);
        return request.Id.Value;
    }
}