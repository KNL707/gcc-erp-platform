
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Repositories
{
    internal sealed class SqlServerPasswordResetTokenRepository(SecurityDbContext db) : IPasswordResetTokenRepository
    {
        public async Task AddAsync(PasswordResetToken token, CancellationToken ct = default)
        {
            await db.PasswordResetTokens.AddAsync(token, ct);
            await db.SaveChangesAsync(ct);
        }

        public async Task<PasswordResetToken?> FindValidByHashAsync(string tokenHash, CancellationToken ct = default)
        {
            var now = DateTimeOffset.UtcNow;
            return await db.PasswordResetTokens
                .FirstOrDefaultAsync(t =>
                    t.TokenHash == tokenHash &&
                    !t.IsUsed &&
                    t.ExpiresAt > now, ct);
        }

        public async Task UpdateAsync(PasswordResetToken token, CancellationToken ct = default)
        {
            db.PasswordResetTokens.Update(token);
            await db.SaveChangesAsync(ct);
        }
    }
}
