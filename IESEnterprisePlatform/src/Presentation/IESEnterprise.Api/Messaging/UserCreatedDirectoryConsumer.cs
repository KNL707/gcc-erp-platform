using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.DomainEvents;
using MassTransit;

// Disambiguation alias — Provisioning.Domain.ValueObjects.TenantId and
// SharedKernel.Domain.ValueObjects.TenantId are two distinct types with the
// same name (a confirmed, previously-documented recurring trap in this
// codebase). UserCreated (SecurityAndAccess) carries the SharedKernel one;
// ITenantRepository (Provisioning) expects the Provisioning one. This file
// needs both, so both must be explicit — never a bare "using ...TenantId;"
// for either namespace here.
using ProvisioningTenantId = IESEnterprise.Platform.Provisioning.Domain.ValueObjects.TenantId;

namespace IESEnterprise.Api.Messaging;

/// <summary>
/// Populates the cross-tenant TenantUserDirectoryEntry read-model whenever a
/// new User is created in ANY tenant.
///
/// LOCATION NOTE: this lives in the Api project, not in
/// IESEnterprise.Platform.Provisioning's own Infrastructure/Messaging folder.
/// Provisioning is a Platform-tier project; SecurityAndAccess (owner of
/// UserCreated) is a Foundation-tier project. Platform must not reference
/// Foundation (backward dependency — confirmed by a real CS0234 when this was
/// first placed inside Provisioning). Api is the composition root and is the
/// one place both SecurityAndAccess and Provisioning are already legitimately
/// referenced together — TenantAdminSeeder.cs (IESEnterprise.Api.Seed) is the
/// existing precedent for exactly this combination (User aggregate +
/// ITenantUserDirectoryRepository in one file), so this follows the same
/// placement rather than inventing a new one.
///
/// This is the consumer TenantUserDirectoryEntry.cs's own doc comment names as
/// the sole intended writer ("created/updated exclusively by
/// UserCreatedDirectoryConsumer") — described but never actually built. See
/// Program.cs's AddMassTransit comment history for the two reverted workaround
/// attempts this replaces (a premature registration based on misreading that
/// comment, and a ResolveTenantIdByEmailQuery bypass attempt that caused a live
/// 500 because SecurityDbContext cannot be constructed before a tenant is
/// resolved — which is the exact problem this step exists to solve).
///
/// Without this consumer, /account/login/identify's FindWorkspacesForEmailQuery
/// — which reads ONLY from this directory, never from security.Users directly —
/// never learns about any user created via the normal
/// CreateUserHandler -> User.Create() -> UserCreated -> outbox pipeline. Only
/// TenantAdminSeeder-created admins (which write the directory entry by hand,
/// entirely bypassing this pipeline — see that file's own comment) could log in
/// before this existed. This consumer closes that gap for every other user.
///
/// Follows the same read-model idiom as SalesPipelineEntry (see Sprint 8):
/// no domain events of its own, no command/handler indirection — the consumer
/// writes directly to the repository, since there is no invariant here beyond
/// "this row exists or it doesn't."
/// </summary>
public sealed class UserCreatedDirectoryConsumer : IConsumer<UserCreated>
{
    private readonly ITenantUserDirectoryRepository _directoryRepository;
    private readonly ITenantRepository _tenantRepository;

    public UserCreatedDirectoryConsumer(
        ITenantUserDirectoryRepository directoryRepository,
        ITenantRepository tenantRepository)
    {
        _directoryRepository = directoryRepository;
        _tenantRepository = tenantRepository;
    }

    public async Task Consume(ConsumeContext<UserCreated> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;

        Console.WriteLine($"[DEBUG] Consume() ENTERED for {context.Message.Email}");
        // ── Idempotency guard ────────────────────────────────────────────────
        // Outbox delivery is at-least-once. ITenantUserDirectoryRepository's own
        // doc comment names ExistsAsync explicitly as the guard for this exact
        // scenario ("outbox redelivery is expected, not exceptional") — same
        // guard TenantAdminSeeder.cs already reuses for its own hand-built write,
        // and the same idempotency discipline CampaignResponseRecordedConsumer
        // uses (fail loudly if the check itself fails, don't silently proceed).
        bool alreadyExists;
        try
        {
            alreadyExists = await _directoryRepository.ExistsAsync(
                evt.Email, evt.TenantId.Value, ct);
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[ERROR] Idempotency check failed for UserCreated {evt.UserId.Value} " +
                $"(tenant {evt.TenantId.Value}): {ex}");
            throw; // let MassTransit retry the whole message
        }

        if (alreadyExists)
        {
            Console.WriteLine(
                $"[INFO] Directory entry for '{evt.Email}' in tenant {evt.TenantId.Value} " +
                "already exists — skipping duplicate delivery.");
            return;
        }

        // ── Resolve TenantSlug ───────────────────────────────────────────────
        // UserCreated carries TenantId but not the slug — resolve it from
        // Provisioning's own Tenant aggregate.
        // ⚠️ evt.TenantId is SharedKernel.Domain.ValueObjects.TenantId (that's what
        // UserCreated carries, per User.cs). ITenantRepository.FindByIdAsync
        // expects Provisioning's own TenantId — convert via .Value, per rule 5.7
        // (every strongly-typed ID here is a plain record wrapping Guid).
        var tenant = await _tenantRepository.FindByIdAsync(
            new ProvisioningTenantId(evt.TenantId.Value), ct);
        if (tenant is null)
        {
            // Should be structurally impossible — a User cannot be created
            // against a TenantId that doesn't exist. Don't let that surprise
            // fail silently if it ever happens.
            var message =
                $"UserCreated for TenantId {evt.TenantId.Value} but no matching " +
                "Tenant was found — cannot resolve slug for directory entry.";
            Console.WriteLine($"[ERROR] {message}");
            throw new InvalidOperationException(message);
        }

        // ⚠️ UNVERIFIED LINE — confirm against the real Tenant.cs before trusting
        // this compiles as written. Inferred from ITenantRepository.FindBySlugAsync
        // taking a TenantSlug VO, plus this codebase's consistent Id.Value VO
        // accessor convention (TenantId.Value, UserId.Value, etc.) — but I have
        // not directly seen Tenant.cs's property declaration for the slug.
        var tenantSlug = tenant.Slug.Value;

        var entry = TenantUserDirectoryEntry.Create(evt.Email, evt.TenantId.Value, tenantSlug);

        try
        {
            await _directoryRepository.AddAsync(entry, ct);
            Console.WriteLine(
                $"[INFO] Directory entry created for '{evt.Email}' -> tenant " +
                $"{evt.TenantId.Value} ('{tenantSlug}').");
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[ERROR] Failed to write directory entry for '{evt.Email}' " +
                $"(tenant {evt.TenantId.Value}): {ex}");
            throw; // let MassTransit retry / dead-letter
        }
    }
}