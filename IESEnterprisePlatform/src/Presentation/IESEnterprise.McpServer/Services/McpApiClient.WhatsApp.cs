namespace IESEnterprise.McpServer.Services;

/// <summary>P6 WhatsApp summarizer — read-only unmatched inbound.</summary>
public sealed partial class McpApiClient
{
    public Task<IReadOnlyList<WhatsAppUnmatchedMessageDto>?> ListPendingWhatsAppUnmatchedAsync(
        string bearerToken, string tenantSlug, Guid tenantId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<WhatsAppUnmatchedMessageDto>>(
            bearerToken, tenantSlug, $"/api/whatsapp/unmatched?tenantId={tenantId}", ct);
}

public sealed record WhatsAppUnmatchedMessageDto(
    Guid Id,
    string FromNumber,
    string MessageBody,
    string Reason,
    int CandidateCount,
    DateTimeOffset ReceivedAt);
