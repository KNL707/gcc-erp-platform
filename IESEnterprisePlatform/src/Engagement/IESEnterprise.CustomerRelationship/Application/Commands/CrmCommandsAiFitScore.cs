using System.Text.Json;
using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

/// <summary>
/// P2-08: human accepts the LLM fit_score suggestion and applies it as the authoritative
/// ReadinessScore via the existing qualification command. Deterministic score remains
/// the only value ReadinessScore holds; fit_score stays a labelled suggestion until accepted.
/// </summary>
[Permission("Lead:Update")]
public sealed record AcceptFitScoreSuggestionCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid LeadId,
    Guid ActorUserId,
    string? ActorDisplayName = null,
    string? ActorEmail = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AcceptFitScoreSuggestionHandler(
    IAiFieldValueRepository aiFieldValueRepository,
    ITenantContext tenantContext,
    IMediator mediator) : ICommandHandler<AcceptFitScoreSuggestionCommand>
{
    public async Task<Unit> Handle(AcceptFitScoreSuggestionCommand command, CancellationToken ct)
    {
        if (!tenantContext.IsResolved)
            throw new CrmDomainException("Tenant context is required to accept an AI fit score.");

        var tenantId = new TenantId(command.TenantId);
        var slug = tenantContext.CurrentTenantSlug;

        var aiValue = await aiFieldValueRepository.FindByEntityAsync(
            "Lead", command.LeadId, "fit_score", tenantId, slug, ct)
            ?? throw new CrmDomainException(
                "No AI fit_score suggestion exists for this lead. Wait for enrichment or regenerate.");

        if (aiValue.IsStale)
            throw new CrmDomainException(
                "The AI fit_score is stale because the lead changed after it was generated. " +
                "Refresh the suggestion before accepting.");

        if (!TryParseScore(aiValue.ValueJson, out var score, out var rationale))
            throw new CrmDomainException("AI fit_score payload could not be parsed.");

        // Authoritative path: same command the UI uses for manual readiness entry.
        await mediator.Send(new SetLeadQualificationDetailsCommand(
            command.TenantId,
            command.BusinessUnitId,
            command.LeadId,
            ReadinessScore: score,
            PurchaseLikelihood: null,
            AccountId: null), ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId,
            slug,
            command.BusinessUnitId,
            SourceContext: "Crm",
            Action: "AiFitScoreAccepted",
            ActorUserId: command.ActorUserId,
            ActorDisplayName: command.ActorDisplayName ?? "User",
            ActorEmail: command.ActorEmail ?? string.Empty,
            EntityType: "Lead",
            EntityId: command.LeadId.ToString(),
            EntityDescription: $"Accepted AI fit_score {score} as ReadinessScore",
            DetailsJson: JsonSerializer.Serialize(new
            {
                source = "fit_score",
                score,
                rationale,
                modelUsed = aiValue.ModelUsed,
                confidence = aiValue.Confidence,
                generatedAt = aiValue.GeneratedAt
            })), ct);

        return Unit.Value;
    }

    private static bool TryParseScore(string valueJson, out int score, out string? rationale)
    {
        score = 0;
        rationale = null;
        try
        {
            using var doc = JsonDocument.Parse(valueJson);
            var root = doc.RootElement;
            // LeadFitScoreResult serializes PascalCase (Score / Rationale)
            if (root.TryGetProperty("Score", out var s))
                score = s.GetInt32();
            else if (root.TryGetProperty("score", out var s2))
                score = s2.GetInt32();
            else
                return false;

            if (score is < 0 or > 100)
                return false;

            if (root.TryGetProperty("Rationale", out var r))
                rationale = r.GetString();
            else if (root.TryGetProperty("rationale", out var r2))
                rationale = r2.GetString();

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
