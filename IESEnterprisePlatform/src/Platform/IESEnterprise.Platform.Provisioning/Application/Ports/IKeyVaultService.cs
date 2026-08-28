namespace IESEnterprise.Platform.Provisioning.Application.Ports;

public interface IKeyVaultService
{
    Task<string?> GetSecretAsync(string key, CancellationToken ct = default);
    Task SetSecretAsync(string key, string value, CancellationToken ct = default);
}