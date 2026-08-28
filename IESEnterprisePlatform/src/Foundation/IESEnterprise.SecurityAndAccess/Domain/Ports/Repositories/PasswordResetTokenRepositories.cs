using IESEnterprise.SecurityAndAccess.Domain.Aggregates;

namespace IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories
{
    public interface IPasswordResetTokenRepository
    {
        Task AddAsync(PasswordResetToken token, CancellationToken ct = default);
        Task<PasswordResetToken?> FindValidByHashAsync(string tokenHash, CancellationToken ct = default);
        Task UpdateAsync(PasswordResetToken token, CancellationToken ct = default);
    }

}
