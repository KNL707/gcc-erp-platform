// Infrastructure/Persistence/Repositories/SqlServerAccessRequestRepositories.cs — implementation ONLY
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerAccessRequestRepository(PlatformDbContext db) : IAccessRequestRepository
{
    public async Task AddAsync(AccessRequest request, CancellationToken ct = default)
    {
        await db.AccessRequests.AddAsync(request, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AccessRequest>> GetAllAsync(CancellationToken ct = default) =>
        await db.AccessRequests.OrderByDescending(x => x.SubmittedAt).ToListAsync(ct);

    public async Task<AccessRequest?> FindByIdAsync(AccessRequestId id, CancellationToken ct = default) =>
        await db.AccessRequests.FirstOrDefaultAsync(x => EF.Property<Guid>(x, "Id") == id.Value, ct);

    public async Task UpdateAsync(AccessRequest request, CancellationToken ct = default)
    {
        db.AccessRequests.Update(request);
        await db.SaveChangesAsync(ct);
    }
}