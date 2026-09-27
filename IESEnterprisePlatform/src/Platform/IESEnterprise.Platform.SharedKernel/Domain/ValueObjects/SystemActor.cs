namespace IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

/// <summary>
/// Sentinel UserId for actions performed by an automated process with no
/// human actor — automated campaign sends, inbound webhook processing, and
/// similar. Deliberately NOT Guid.Empty: this project already carries one
/// unrelated instance of Guid.Empty-as-missing-actor as known tech debt
/// (QualifyLeadRequest.UserId, issue #52) — that was an accidental gap, not
/// a chosen convention. Using the same value here would make a real,
/// intentional convention visually indistinguishable from that accident in
/// logs and data. This constant is fixed, well-known, and non-empty
/// specifically so it reads unambiguously as "the system did this," not
/// "nobody remembered to set this."
///
/// No foreign-key constraint exists today on any column that stores this
/// value (confirmed for Activity.CreatedByUserId/AssignedToUserId in
/// ActivityConfiguration.cs — plain required Guid columns, no HasOne
/// relationship to security.Users) — safe to use without a matching row.
///
/// RECOMMENDED FOLLOW-UP, not done here: seed a real "System" user row in
/// security.Users per tenant, using this exact ID, matching
/// AdminUserSeeder's existing seeding pattern. That would let the existing
/// uploader/actor name-resolution convention (rule 5.28 — per-page
/// Dictionary&lt;Guid,string&gt; cache around a user-detail lookup) resolve this
/// ID to a real display name ("System") instead of falling back to a
/// shortened GUID. Until that's seeded, UI showing this ID will just show
/// the fallback shortened-GUID text — cosmetically imperfect, not broken.
/// </summary>
public static class SystemActor
{
    public static readonly Guid Id = Guid.Parse("00000000-0000-0000-0000-000000000001");
}