using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Provisioning.Infrastructure;

/// <summary>
/// Seeds a default platform operator on first startup if none exist.
/// Mirrors DevTenantSeeder's shape exactly (IHostedService, scoped repo
/// resolution, idempotency check before create).
///
/// DEV-ONLY, same as DevTenantSeeder — see the flagged gap below re: production.
/// </summary>
public sealed class PlatformOperatorSeeder(IServiceProvider serviceProvider, ILogger<PlatformOperatorSeeder> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!IsDevEnvironment()) return;

        await using var scope = serviceProvider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPlatformOperatorRepository>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        const string email = "ops-admin@ies-enterprise.internal";

        var existing = await repository.FindByEmailAsync(email, cancellationToken);
        if (existing is not null)
        {
            logger.LogInformation("PlatformOperatorSeeder: operator '{Email}' already exists — skipping.", email);
            return;
        }

        var password = config["PlatformOperator:SeedPassword"] ?? "OpsAdmin@2026-Change-Me";
        var credential = OperatorCredential.HashPassword(password);

        var op = PlatformOperator.Create(email, "Platform Administrator", credential);
        await repository.AddAsync(op, cancellationToken);

        logger.LogInformation(
            "PlatformOperatorSeeder: created operator '{Email}' (Id: {OperatorId}).",
            email, op.Id.Value);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static bool IsDevEnvironment() =>
        Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development"
        || Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") == "Development";
}