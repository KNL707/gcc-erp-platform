using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using MediatR;
using System.Security.Cryptography;

namespace IESEnterprise.SecurityAndAccess.Application.Commands;

// ── Request a reset — ALWAYS succeeds from the caller's perspective (Q4: safe option) ──
public sealed record RequestPasswordResetCommand(string Email, Guid TenantId)
    : IRequest<RequestPasswordResetResult>;

public sealed record RequestPasswordResetResult(bool EmailSent, string? RawTokenForEmail, string? UserFullName);

internal sealed class RequestPasswordResetHandler(
    IUserRepository userRepo,
    IPasswordResetTokenRepository tokenRepo)
    : IRequestHandler<RequestPasswordResetCommand, RequestPasswordResetResult>
{
    public async Task<RequestPasswordResetResult> Handle(RequestPasswordResetCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var user = await userRepo.FindByEmailAsync(cmd.Email.Trim().ToLowerInvariant(), tenantId, ct);

        // Deliberately returns the SAME "success" shape whether or not the
        // user exists — Q4 confirmed: never disclose account existence here.
        // The caller (Program.cs) shows the identical neutral message either way.
        if (user is null || !user.IsActive)
            return new RequestPasswordResetResult(EmailSent: false, RawTokenForEmail: null, UserFullName: null);

        // Opaque random token — NOT a JWT, matches this codebase's existing
        // local-auth pattern (raw SHA256-hashed secrets, no signed tokens).
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var tokenHash = Convert.ToBase64String(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawToken)));

        var token = PasswordResetToken.Create(tenantId, user.Id.Value, tokenHash);
        await tokenRepo.AddAsync(token, ct);

        // Raw token only ever exists here and in the email — never persisted.
        return new RequestPasswordResetResult(EmailSent: true, RawTokenForEmail: rawToken, UserFullName: user.FullName);
    }
}

// ── Complete a reset ──────────────────────────────────────────────────────
public sealed record ResetPasswordCommand(string RawToken, Guid TenantId, string NewPassword)
    : IRequest<bool>;

internal sealed class ResetPasswordHandler(
    IUserRepository userRepo,
    IPasswordResetTokenRepository tokenRepo)
    : IRequestHandler<ResetPasswordCommand, bool>
{
    public async Task<bool> Handle(ResetPasswordCommand cmd, CancellationToken ct)
    {
        var tokenHash = Convert.ToBase64String(
            SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(cmd.RawToken)));

        var token = await tokenRepo.FindValidByHashAsync(tokenHash, ct);
        if (token is null)
            return false; // invalid, expired, or already used

        var tenantId = new TenantId(cmd.TenantId);
        var user = await userRepo.FindByIdAsync(new UserId(token.UserId), tenantId, ct);
        if (user is null || !user.IsActive)
            return false;

        // Matches AdminUserSeeder/login's SHA256 pattern exactly — NOT PBKDF2,
        // despite HashedCredential.From()'s default parameter. Explicit here
        // on purpose; see the algorithm-mismatch note in this delivery.
        var newHash = Convert.ToBase64String(
            SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(cmd.NewPassword)));

        user.ResetPassword(HashedCredential.From(newHash, PasswordHashAlgorithm.Sha256));
        await userRepo.UpdateAsync(user, ct);

        token.MarkUsed();
        await tokenRepo.UpdateAsync(token, ct);

        return true;
    }
}