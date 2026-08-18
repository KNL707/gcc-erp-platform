using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Handlers;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using MediatR;
// TODO — CONFIRM BEFORE COMPILING: HashedCredential and PasswordHashAlgorithm's
// namespace is not confirmed from any file I've seen. ChangeUserPasswordHandler
// (SecurityCommandHandlers.cs) uses both unqualified, meaning that file already
// has the correct using — copy it from there rather than guessing here. Likely
// `IESEnterprise.SecurityAndAccess.Domain.ValueObjects` by naming convention,
// but "likely" is not "confirmed" — check the top of SecurityCommandHandlers.cs
// directly before assuming this compiles as-is.

namespace IESEnterprise.SecurityAndAccess.Application.Commands;

/// <summary>
/// Session L4 — ClarionSuite login restyle, Must-Change-Password enforcement.
///
/// Used ONLY by POST /account/login/change-password (Api/Program.cs), reached
/// when LoginContextDto.MustChangePassword is true immediately after a
/// successful password check in /account/login/password.
///
/// Deliberately NOT [Permission]-gated — same reasoning as GetTenantStatusQuery
/// (Platform.Provisioning): there is no authenticated principal at this point
/// in the login flow for AuthorisationBehaviour to check a role against.
///
/// Deliberately takes Email + CurrentPassword rather than an authenticated
/// UserId (unlike ChangeUserPasswordCommand, which assumes an already-signed-in
/// caller changing their own password from inside the app). CurrentPassword
/// IS re-verified here even though /account/login/password already verified it
/// moments earlier in the same login attempt — that proof does not survive the
/// HTTP redirect to this screen, and re-deriving trust from a bare
/// email+tenantId querystring would reopen a pre-auth oracle (anyone could
/// force a password change for any email without ever proving the current
/// password). Re-asking is the safe choice, not an oversight.
///
/// Password verification/hashing logic (PasswordHelper.Hash/.Verify,
/// user.ChangePassword()) is IDENTICAL to ChangeUserPasswordHandler's — not
/// reimplemented, to avoid a second, subtly-different hashing code path.
/// </summary>
public sealed record ForcedPasswordChangeCommand(
    Guid TenantId,
    string Email,
    string CurrentPassword,
    string NewPassword) : ICommand<Unit>;

internal sealed class ForcedPasswordChangeHandler(IUserRepository userRepo)
    : IRequestHandler<ForcedPasswordChangeCommand, Unit>
{
    public async Task<Unit> Handle(ForcedPasswordChangeCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);

        var user = await userRepo.FindByEmailAsync(
            cmd.Email.Trim().ToLowerInvariant(), tenantId, ct);

        // Deliberately ONE generic message for both "user doesn't exist" and
        // "current password is wrong" — unlike ChangeUserPasswordHandler,
        // which distinguishes the two (safe there, because that handler only
        // runs for an already-authenticated, already-permission-checked
        // caller acting on a known UserId). Here, the caller is still
        // unauthenticated at the moment this specific command runs, so
        // distinguishing the two messages would leak which emails have
        // accounts in this tenant — same class of risk this whole session
        // has been guarding against.
        if (user is null || !user.IsActive)
            throw new InvalidOperationException("Invalid email or password.");

        if (!PasswordHelper.Verify(cmd.CurrentPassword, user.PasswordCredential.Hash))
            throw new InvalidOperationException("Invalid email or password.");

        var hash = PasswordHelper.Hash(cmd.NewPassword);
        var credential = HashedCredential.From(hash, PasswordHashAlgorithm.Sha256);

        // Also clears MustChangePassword — confirmed via User.cs's own doc
        // comment on ChangePassword(). No separate reset call needed here.
        user.ChangePassword(credential);
        await userRepo.UpdateAsync(user, ct);

        return Unit.Value;
    }
}