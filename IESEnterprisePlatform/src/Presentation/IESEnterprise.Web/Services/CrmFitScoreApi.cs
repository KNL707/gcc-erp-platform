using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using IESEnterprise.Web.Auth;

namespace IESEnterprise.Web.Services;

/// <summary>
/// P2-08: thin client for accept-fit-score (keeps ApiClient.cs untouched).
/// Register: <c>builder.Services.AddScoped&lt;CrmFitScoreApi&gt;();</c>
/// </summary>
public sealed class CrmFitScoreApi(
    IHttpClientFactory factory,
    TenantSlugAccessor slugAccessor,
    BearerTokenAccessor tokenAccessor)
{
    private readonly HttpClient _http = factory.CreateClient("api");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task AcceptFitScoreSuggestionAsync(
        Guid tenantId,
        Guid leadId,
        Guid businessUnitId,
        Guid actorUserId,
        string? actorDisplayName = null,
        string? actorEmail = null,
        CancellationToken ct = default)
    {
        var body = new
        {
            businessUnitId,
            actorUserId,
            actorDisplayName,
            actorEmail
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/crm/leads/{leadId}/accept-fit-score?tenantId={tenantId}")
        {
            Content = JsonContent.Create(body, options: JsonOpts)
        };

        var slug = slugAccessor.Slug;
        if (!string.IsNullOrWhiteSpace(slug))
            request.Headers.TryAddWithoutValidation("X-Tenant-Slug", slug);

        var token = tokenAccessor.Token;
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await _http.SendAsync(request, ct);
        if (response.IsSuccessStatusCode)
            return;

        string? detail = null;
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(JsonOpts, ct);
            detail = problem?.Detail
                ?? (problem?.Errors is { Length: > 0 } ? problem.Errors[0] : null);
        }
        catch
        {
            /* fall through */
        }

        throw new InvalidOperationException(
            !string.IsNullOrWhiteSpace(detail)
                ? detail
                : $"Accept fit score failed ({(int)response.StatusCode} {response.ReasonPhrase}).");
    }

    private sealed record ProblemBody(
        [property: JsonPropertyName("detail")] string? Detail,
        [property: JsonPropertyName("errors")] string[]? Errors);
}
