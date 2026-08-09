using System.IdentityModel.Tokens.Jwt;

namespace IESEnterprise.McpServer;

/// <summary>
/// Per-request context populated from the incoming HTTP request's bearer token.
/// This is NOT a trust boundary — the claims decoded here are for tool-side
/// convenience (fail fast with a clear message instead of waiting on a 403
/// round-trip). The REAL enforcement happens server-side in IESEnterprise.Api
/// via AuthorisationBehaviour + [Permission] + IBusinessUnitScoped, exactly as
/// it does for Blazor callers today. Nothing in this class should ever be used
/// to grant access — only to forward the token and offer early, friendlier
/// error messages.
///
/// Registered as Scoped so one instance exists per MCP tool invocation (each
/// invocation rides its own HTTP request under the streamable-HTTP transport).
/// </summary>
public sealed class McpToolContext
{
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private string? _rawToken;
    private bool _decoded;
    private Guid? _tenantId;
    private Guid? _userId;
    private IReadOnlyList<Guid>? _allowedBusinessUnitIds;
    private IReadOnlyList<string>? _roles;

    public McpToolContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }


    // NEW — used by Web calling tool methods in-process. The token is
    // already known (from BearerTokenAccessor) — there is no inbound MCP
    // request to read a header off, so this bypasses that lookup entirely.
    // EnsureDecoded() below still runs against this token, so TenantId/
    // UserId/Roles convenience decoding works identically either way.
    public McpToolContext(string knownBearerToken)
    {
        _rawToken = knownBearerToken;
    }

    /// <summary>
    /// The raw bearer token as received on this request's Authorization header,
    /// with no "Bearer " prefix. This is the ONLY thing that gets forwarded to
    /// McpApiClient — every tool method takes this and passes it straight
    /// through to the Api, which re-validates and re-authorizes it exactly as
    /// it would for any other caller.
    /// </summary>
    public string? BearerToken
    {
        get
        {
            if (_rawToken is not null)
            {
                return _rawToken;
            }

            var httpContext = _httpContextAccessor?.HttpContext;

            if (httpContext is null)
            {
                throw new InvalidOperationException(
                    "DIAGNOSTIC: HttpContext was null at tool-invocation time — " +
                    "IHttpContextAccessor is not resolving a request context here.");
            }

            var header = httpContext.Request.Headers.Authorization.ToString();
            if (string.IsNullOrWhiteSpace(header))
            {
                throw new InvalidOperationException(
                    "DIAGNOSTIC: HttpContext WAS available, but no Authorization header " +
                    "was present on THIS request.");
            }

            if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"DIAGNOSTIC: Authorization header present but malformed: '{header}'");
            }

            _rawToken = header["Bearer ".Length..].Trim();
            return _rawToken;
        }
    }

    /// <summary>
    /// True when a bearer token was present on this request at all. Tools
    /// should check this FIRST and return a clear "not authenticated" tool
    /// error rather than calling McpApiClient with a null token (which the
    /// Api would reject anyway, just less legibly for the model to reason
    /// about).
    /// </summary>
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(BearerToken);

    /// <summary>
    /// Returns the bearer token, or throws a clear, tool-facing message if
    /// none was present. Every tool/resource method should call this instead
    /// of reading BearerToken directly — it's the single place that owns the
    /// "not authenticated" error wording, and it eliminates the CS8604
    /// nullable-reference build error that comes from passing the raw
    /// nullable BearerToken straight into McpApiClient's non-null parameters.
    ///
    /// Deliberately throws rather than returning a sentinel/empty string —
    /// the MCP SDK's pipeline surfaces the exception as a tool-call error
    /// back to the model, which is the correct behaviour here (same as
    /// DiagnosticsTools.Ping's explicit early-return message, just
    /// centralized so it isn't re-implemented per tool).
    /// </summary>
    public string RequireBearerToken()
    {
        return BearerToken ?? throw new InvalidOperationException(
            "No bearer token was present on this request. The MCP client " +
            "must supply a valid IES Enterprise access token before any " +
            "tool call will succeed.");
    }

    /// <summary>
    /// Client-side decode of the tenant_id claim, for early validation only.
    /// CONFIRM this claim name matches exactly what BuildLoginClaims in
    /// Api/Program.cs actually emits — v9/v14 document "tenant_id" but this
    /// must be verified against the live BuildLoginClaims function before
    /// trusting it, not assumed from the handoff doc alone.
    /// </summary>
    public Guid? TenantId
    {
        get
        {
            EnsureDecoded();
            return _tenantId;
        }
    }

    /// <summary>
    /// Client-side decode of the "sub" claim (the real user GUID, per Session
    /// C1's fix — v14 confirms "sub" carries a genuine user id in the JWT).
    /// </summary>
    public Guid? UserId
    {
        get
        {
            EnsureDecoded();
            return _userId;
        }
    }

    /// <summary>
    /// Returns the caller's real user id, or throws if the token's "sub"
    /// claim was missing/unparsable. Used anywhere a write needs a genuine
    /// user id for attribution (e.g. attachment uploads) — deliberately
    /// fails loudly rather than silently falling back to Guid.Empty, which
    /// would reintroduce the exact class of bug tracked as issue #52
    /// elsewhere in this codebase, just in a new tool.
    /// </summary>
    public Guid RequireUserId()
    {
        return UserId ?? throw new InvalidOperationException(
            "Could not determine the caller's user id from the bearer token's " +
            "'sub' claim. This action requires a real, attributable user id and " +
            "will not proceed with a blank one.");
    }

    /// <summary>
    /// Client-side decode of the comma-separated "allowed_bus" claim. Used
    /// ONLY so a tool can fail fast with "you don't have access to that BU"
    /// instead of a raw 403 — the Api independently re-checks this via
    /// DataAccessPolicy on every call regardless of what this property says.
    /// </summary>
    public IReadOnlyList<Guid> AllowedBusinessUnitIds
    {
        get
        {
            EnsureDecoded();
            return _allowedBusinessUnitIds ?? [];
        }
    }

    public IReadOnlyList<string> Roles
    {
        get
        {
            EnsureDecoded();
            return _roles ?? [];
        }
    }

    private void EnsureDecoded()
    {
        if (_decoded)
        {
            return;
        }

        _decoded = true;

        var token = BearerToken;
        if (token is null)
        {
            return;
        }

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwt = handler.ReadJwtToken(token);

            _tenantId = TryGetGuidClaim(jwt, "tenant_id");
            _userId = TryGetGuidClaim(jwt, "sub");

            var allowedBusRaw = jwt.Claims.FirstOrDefault(c => c.Type == "allowed_bus")?.Value;
            _allowedBusinessUnitIds = string.IsNullOrWhiteSpace(allowedBusRaw)
                ? []
                : allowedBusRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Where(s => Guid.TryParse(s, out _))
                    .Select(Guid.Parse)
                    .ToList();

            _roles = jwt.Claims.Where(c => c.Type == "role").Select(c => c.Value).ToList();
        }
        catch
        {
            // A malformed/expired token decodes to "nothing known" here — the
            // Api will reject it properly on the actual call. Never throw
            // from this convenience decode; that would turn a UX nicety into
            // a hard crash for every tool invocation.
        }
    }

    private static Guid? TryGetGuidClaim(JwtSecurityToken jwt, string claimType)
    {
        var raw = jwt.Claims.FirstOrDefault(c => c.Type == claimType)?.Value;
        return Guid.TryParse(raw, out var value) ? value : null;
    }
}