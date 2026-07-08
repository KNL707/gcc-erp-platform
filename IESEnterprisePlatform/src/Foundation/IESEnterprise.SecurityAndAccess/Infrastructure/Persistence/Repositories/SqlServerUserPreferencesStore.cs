using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Repositories;

// ASSUMPTION (not verified against a file I've seen): the Security bounded
// context's DbContext is named SecurityDbContext, per this codebase's own
// stated convention (rule 5.14 — "[Context]DbContext.cs"). If the real class
// has a different name, rename the constructor parameter type below — nothing
// else in this file depends on the name.
internal sealed class SqlServerUserPreferencesStore(SecurityDbContext db) : IUserPreferencesStore
{
    public async Task<string?> GetThemeAsync(Guid userId, Guid tenantId, CancellationToken ct = default)
    {
        var row = await db.Set<UserPreferencesRow>()
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.TenantId == tenantId, ct);
        return row?.Theme;
    }

    public async Task SetThemeAsync(Guid userId, Guid tenantId, string? theme, CancellationToken ct = default)
    {
        var row = await db.Set<UserPreferencesRow>()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.TenantId == tenantId, ct);

        if (row is null)
        {
            row = new UserPreferencesRow
            {
                UserId = userId,
                TenantId = tenantId,
                Theme = theme,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            db.Set<UserPreferencesRow>().Add(row);
        }
        else
        {
            row.Theme = theme;
            row.UpdatedAt = DateTimeOffset.UtcNow;
        }

        // Plain SaveChangesAsync — no dispatcher, no domain events. This is not
        // an aggregate mutation (rule 5.8's "AddAsync must save + dispatch"
        // deliberately does not apply here — there is nothing to dispatch).
        await db.SaveChangesAsync(ct);
    }
}