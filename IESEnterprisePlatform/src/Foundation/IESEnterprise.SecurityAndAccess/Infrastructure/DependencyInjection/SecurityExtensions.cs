using FluentValidation;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SecurityAndAccess.Application.Handlers;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Application.Validators;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Outbox;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Repositories;
using IESEnterprise.SecurityAndAccess.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.DependencyInjection;

public static class SecurityExtensions
{
    /// <summary>
    /// Registers all SecurityAndAccess services. Call AFTER AddMassTransit (rule 5.16).
    /// </summary>
    public static IServiceCollection AddSecurityAndAccess(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // ── DbContext — per-request using tenant connection resolver ──────────
        services.AddDbContext<SecurityDbContext>((sp, opts) =>
        {
            var tenantContext = sp.GetRequiredService<ITenantContext>();
            var connectionResolver = sp.GetRequiredService<ITenantConnectionResolver>();

            var connString = connectionResolver.Resolve(tenantContext.CurrentTenantSlug, "security");

            var schemaResolver = sp.GetRequiredService<ITenantSchemaResolver>();

            opts.UseSqlServer(connString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "security"));

            // Session 7 — blocks writes for Suspended/Readonly tenants, pre-SaveChanges.
            // Registered here (runtime), NOT in SecurityDbContextFactory (design-time
            // migrations tooling) — see TenantReadOnlySaveChangesInterceptor's doc comment.

            opts.AddInterceptors(
                new TenantReadOnlySaveChangesInterceptor(tenantContext, sp.GetRequiredService<ITenantStore>()),
                new PoolTenantConnectionInterceptor(tenantContext,
                            sp.GetRequiredService<ILoggerFactory>().CreateLogger<PoolTenantConnectionInterceptor>()));
        });
        // ── Seeding factory (used by AdminUserSeeder to bypass ITenantContext) ─
        services.AddTransient<SeededSecurityDbContextFactory>();  // Transient — resolves scoped ITenantConnectionResolver per-call

        // ── ISecurityQueryContext — same lifetime as DbContext ────────────────
        services.AddScoped<ISecurityQueryContext>(sp => sp.GetRequiredService<SecurityDbContext>());

        // ── Repositories ──────────────────────────────────────────────────────
        services.AddScoped<IUserRepository, SqlServerUserRepository>();
        services.AddScoped<IApplicationRoleRepository, SqlServerApplicationRoleRepository>();
        services.AddScoped<IDataAccessPolicyRepository, SqlServerDataAccessPolicyRepository>();
        services.AddScoped<IOutboxDispatcher,MassTransitOutboxDispatcher>();
        services.AddScoped<IPasswordResetTokenRepository, SqlServerPasswordResetTokenRepository>();
        // SqlServerUserPreferencesStore confirmed working: table schema verified
        // (security.UserPreferences — UserId, TenantId, Theme, UpdatedAt columns
        // all present), migration applied. Swapped in from the temporary
        // NoOpUserPreferencesStore placeholder, which was silently accepting
        // writes and doing nothing — that was the actual root cause of theme
        // preferences never persisting across login sessions.
        services.AddScoped<IESEnterprise.SecurityAndAccess.Application.Ports.IUserPreferencesStore,
            IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Repositories.SqlServerUserPreferencesStore>();

        // ── Password hasher (ASP.NET Core Identity convention) ────────────────
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

        // FluentValidation — register all validators from this assembly
        services.AddValidatorsFromAssemblyContaining<CreateUserValidator>();

        // ── MediatR handlers registered via AddMediatR in Api project ─────────
        // Register MediatR handlers from this assembly
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(SecurityExtensions).Assembly));

        // ── Permission service (consumed by IESEnterprise.Reporting and AuthorisationBehaviour) ──
        services.AddHttpContextAccessor();
        services.TryAddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddScoped<IESEnterprise.SecurityAndAccess.Application.Ports.IPermissionService,
                           SqlServerPermissionService>();

        return services;
    }
}