using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Application.Services;

/// <summary>
/// CM-8 — when CRM records Email OptedOut, upsert EmailSuppression so
/// CampaignSendWorker blocks sends without cross-context CRM reads (ADR-004).
/// </summary>
public sealed class ConsentEmailSuppressionBridge(IEmailSuppressionRepository suppressions)
{
    public Task ApplyEmailOptOutAsync(
        Guid tenantId,
        string email,
        string? source = "ConsentLedger",
        CancellationToken ct = default)
    {
        var row = EmailSuppression.Create(
            new TenantId(tenantId),
            email,
            reason: "OptedOut",
            source: source);
        return suppressions.UpsertAsync(row, ct);
    }
}
