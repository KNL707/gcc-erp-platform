using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace IESEnterprise.McpServer.Services;

public sealed class McpAuthOptions
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ClientId { get; set; } = "ies-web";
    public string ClientSecret { get; set; } = string.Empty;
}

public sealed class McpTokenService(
    HttpClient http,
    IOptionsMonitor<McpAuthOptions> options,
    ILogger<McpTokenService> logger)
{
    private string? _accessToken;
    private string? _refreshToken;
    private DateTimeOffset _expiresAt;

    public async Task<string> GetAccessTokenAsync(CancellationToken ct = default)
    {
        if (_accessToken is not null && DateTimeOffset.UtcNow < _expiresAt.AddMinutes(-1))
            return _accessToken;

        return _refreshToken is not null
            ? await RefreshAsync(ct)
            : await PasswordLoginAsync(ct);
    }

    private Task<string> PasswordLoginAsync(CancellationToken ct)
    {
        var o = options.CurrentValue;
        if (string.IsNullOrWhiteSpace(o.Username) || string.IsNullOrWhiteSpace(o.Password))
            throw new InvalidOperationException(
                "McpAuth:Username/Password not configured — set via user-secrets, not appsettings.json.");

        return ExchangeAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["username"] = o.Username,
            ["password"] = o.Password,
            ["client_id"] = o.ClientId,
            ["client_secret"] = o.ClientSecret,
            ["scope"] = "openid profile email roles offline_access",
        }, ct);
    }

    private async Task<string> RefreshAsync(CancellationToken ct)
    {
        var o = options.CurrentValue;
        try
        {
            return await ExchangeAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = _refreshToken!,
                ["client_id"] = o.ClientId,
                ["client_secret"] = o.ClientSecret,
            }, ct);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Refresh token rejected — falling back to a fresh password login.");
            _refreshToken = null;
            return await PasswordLoginAsync(ct);
        }
    }

    private async Task<string> ExchangeAsync(Dictionary<string, string> form, CancellationToken ct)
    {
        using var response = await http.PostAsync("/connect/token", new FormUrlEncodedContent(form), ct);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: ct)
            ?? throw new InvalidOperationException("Empty response from /connect/token.");

        _accessToken = payload.AccessToken;
        _refreshToken = payload.RefreshToken ?? _refreshToken;
        _expiresAt = DateTimeOffset.UtcNow.AddSeconds(payload.ExpiresIn);
        return _accessToken;
    }
}

internal sealed record TokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn);