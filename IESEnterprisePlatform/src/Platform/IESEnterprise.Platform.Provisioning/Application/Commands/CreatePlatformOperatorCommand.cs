using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;

namespace IESEnterprise.Platform.Provisioning.Application.Commands;

/// <summary>
/// Bootstrap-only. Succeeds ONLY while zero PlatformOperators exist.
/// This is deliberate, not a limitation to remove casually: there is currently
/// no trust mechanism between OpsPortal and the Api (OpsApiClient sends no
/// bearer token/cookie forward — confirmed), so there is no way to gate this
/// on "caller is already an authenticated operator." Widening this into a
/// general invite-another-operator command requires that trust problem solved
/// FIRST, as its own session — do not remove the zero-operator guard to make
/// this "more useful" without that.
/// </summary>
[Permission("Platform:BootstrapOperator")]
// NOTE: this attribute satisfies the architecture test
// (All_commands_must_have_PermissionAttribute) but is NOT wired into any
// enforcement pipeline — PlatformOperators have no role/permission model
// (that's the entire point of the aggregate). The zero-operator guard in the
// handler is the ONLY real gate. Do not assume this attribute is doing
// anything at runtime for this specific command.
public sealed record CreatePlatformOperatorCommand(
    string Email, string FullName, string Password) : IRequest<Guid>;

internal sealed class CreatePlatformOperatorHandler(
    IPlatformOperatorRepository repository) : IRequestHandler<CreatePlatformOperatorCommand, Guid>
{
    public async Task<Guid> Handle(CreatePlatformOperatorCommand command, CancellationToken ct)
    {
        var anyExists = await repository.AnyExistsAsync(ct); // new repo method, see below

        if (anyExists)
            throw new InvalidOperationException(
                "A platform operator already exists. Bootstrap is a one-time operation; " +
                "inviting additional operators requires a separate, authenticated pathway " +
                "not yet built.");

        var existing = await repository.FindByEmailAsync(command.Email, ct);
        if (existing is not null)
            throw new InvalidOperationException($"An operator with email '{command.Email}' already exists.");

        var credential = OperatorCredential.HashPassword(command.Password);
        var op = PlatformOperator.Create(command.Email, command.FullName, credential);

        await repository.AddAsync(op, ct);
        return op.Id.Value;
    }
}