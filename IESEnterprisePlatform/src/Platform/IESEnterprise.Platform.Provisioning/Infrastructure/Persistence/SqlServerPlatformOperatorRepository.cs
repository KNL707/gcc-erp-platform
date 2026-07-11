using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerPlatformOperatorRepository(
    PlatformDbContext db) // NOTE: confirm exact dispatcher interface name/namespace —
                                       // mirrored from rule 5.8's canonical AddAsync shape; I don't
                                       // have Provisioning's existing repository files to confirm
                                       // the exact type name used elsewhere in this project.
    : IPlatformOperatorRepository
{
    public async Task AddAsync(PlatformOperator op, CancellationToken ct = default)
    {
        await db.PlatformOperators.AddAsync(op, ct);
        await db.SaveChangesAsync(ct);
        op.ClearDomainEvents();
    }

    public Task<PlatformOperator?> FindByEmailAsync(string email, CancellationToken ct = default) =>
        db.PlatformOperators.FirstOrDefaultAsync(
            o => EF.Property<string>(o, "Email") == email.Trim().ToLowerInvariant(), ct);
    // EF.Property used here for the scalar Email match too, defensively —
    // Email is a plain string (not a VO), so ordinary o.Email == email would
    // be fine, but keeping the pattern consistent with rule 5.11 costs nothing.

    public Task<PlatformOperator?> FindByIdAsync(PlatformOperatorId id, CancellationToken ct = default) =>
        db.PlatformOperators.FirstOrDefaultAsync(
            o => EF.Property<Guid>(o, "OperatorId") == id.Value, ct);

    public async Task UpdateAsync(PlatformOperator op, CancellationToken ct = default)
    {
        db.PlatformOperators.Update(op);
        await db.SaveChangesAsync(ct);
        op.ClearDomainEvents();
    }
    public Task<bool> AnyExistsAsync(CancellationToken ct = default) =>
    db.PlatformOperators.AnyAsync(ct);
}