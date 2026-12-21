namespace IESEnterprise.ActivityLog.Domain.ValueObjects;

/// <summary>
/// Discriminator for the polymorphic Activity aggregate.
/// WhatsAppMessage and Email are reserved for future tracks
/// (Productivity Gap Closure Plan v1, Track 5) — not implemented yet.
/// </summary>
public enum ActivityType
{
    Task = 1,
    Call = 2,
    Meeting = 3,
    Note = 4,
    Email = 5,
    WhatsAppMessage = 6 // reserved — Track 5
}

/// <summary>
/// Applies to Task/Call/Meeting. For Note, always defaults to Completed
/// (a Note is never "open" — see ACT-1 session note on this decision).
/// </summary>
public enum ActivityStatus
{
    Open = 1,
    Completed = 2,
    Cancelled = 3
}

/// <summary>
/// The aggregate type an Activity is linked to. Stored as a bare
/// discriminator + Guid — NEVER a real foreign key, since a single
/// column cannot reference multiple tables (rule 5.45).
/// SLS-24: added Customer, Quote, SalesOrder, SalesContract (Sales commercial types).
/// Persist with string conversion (existing rows use enum name strings).
/// </summary>
public enum RelatedEntityType
{
    Lead = 1,
    Account = 2,
    Contact = 3,
    Opportunity = 4,
    // SLS-24 — Sales commercial / document types (additive; no renumber of existing)
    Customer = 5,
    Quote = 6,
    SalesOrder = 7,
    SalesContract = 8
}

/// <summary>Applies only to Activity.Type == WhatsAppMessage.</summary>
public enum WhatsAppDirection
{
    Inbound = 1,
    Outbound = 2
}

/// <summary>
/// ActivityLog's OWN delivery-status vocabulary for a WhatsApp message.
/// Deliberately NOT the same type as
/// IESEnterprise.WhatsAppGateway.Domain.Ports.WhatsAppDeliveryStatus —
/// this context does not take a domain dependency on WhatsAppGateway.
/// WA-3's webhook/send handler translates the gateway's status into this
/// one at the boundary, same as every other cross-context translation in
/// this codebase. Only meaningful for Direction == Outbound — an inbound
/// message has no delivery status (see
/// Activity.UpdateWhatsAppDeliveryStatus's guard).
/// </summary>
public enum WhatsAppMessageStatus
{
    Sent = 1,
    Delivered = 2,
    Read = 3,
    Failed = 4,
    Unknown = 5
}
