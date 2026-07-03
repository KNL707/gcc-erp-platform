using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

/// <summary>
/// Strongly-typed ID for OpportunityStageAttachment. Plain record, no interface
/// (rule 5.7 — IStronglyTypedId&lt;&gt; does not exist in this codebase).
/// </summary>
public sealed record OpportunityStageAttachmentId(Guid Value)
{
    public static OpportunityStageAttachmentId New() => new(Guid.NewGuid());
}

/// <summary>
/// Allowed file types for opportunity stage attachments. Stored as string via
/// HasConversion&lt;string&gt;() in EF configuration (Session 2) — never as int,
/// to keep migrations stable if the enum order changes.
/// </summary>
public enum AttachmentFileType
{
    Pdf = 1,
    Doc = 2,
    Docx = 3
}

/// <summary>
/// A single document attached to an Opportunity at a specific pipeline stage.
///
/// UBIQUITOUS_LANGUAGE: "Attachment" / "Stage Document".
///
/// Deliberately modeled as its OWN aggregate root — not as an entity inside the
/// Opportunity aggregate — so that loading an Opportunity for normal pipeline
/// operations (advance stage, mark won/lost, update value) never pulls file
/// bytes into memory. The Opportunity aggregate has zero knowledge of this type;
/// the relationship is by OpportunityId reference only (ADR-004 style boundary,
/// applied within a single bounded context rather than across contexts).
///
/// Invariants:
/// - File must not be empty
/// - File must not exceed MaxFileSizeBytes (10MB — confirmed per implementation plan Q5)
/// - Once uploaded, attachments are immutable except for soft-delete
///   (no edit-in-place — re-upload as a new attachment instead)
/// </summary>
public sealed class OpportunityStageAttachment : AggregateRoot<OpportunityStageAttachmentId>
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public OpportunityId OpportunityId { get; private set; } = null!;

    /// <summary>
    /// The pipeline stage this document is tagged against. Stores the
    /// OpportunityStatus enum name as a string (e.g. "Proposal", "Negotiation")
    /// rather than a strongly-typed reference, since a document's stage tag is
    /// informational metadata, not a live link to the Opportunity's current
    /// status — the two are intentionally allowed to diverge (a document
    /// uploaded while in "Proposal" stays tagged "Proposal" even after the
    /// Opportunity later advances past it).
    /// </summary>
    public string Stage { get; private set; } = null!;

    public string FileName { get; private set; } = null!;
    public AttachmentFileType FileType { get; private set; }
    public long FileSizeBytes { get; private set; }
    public byte[] FileData { get; private set; } = null!;
    public string? Description { get; private set; }
    public Guid UploadedByUserId { get; private set; }
    public string? UploadedByUserName { get; private set; }
    public DateTimeOffset UploadedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public Guid? DeletedByUserId { get; private set; }

    // EF Core constructor
    private OpportunityStageAttachment() : base(OpportunityStageAttachmentId.New()) { }

    private OpportunityStageAttachment(
        OpportunityStageAttachmentId id,
        TenantId tenantId,
        Guid businessUnitId,
        OpportunityId opportunityId,
        string stage,
        string fileName,
        AttachmentFileType fileType,
        byte[] fileData,
        Guid uploadedByUserId,
        string? uploadedByUserName,
        string? description) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        OpportunityId = opportunityId;
        Stage = stage;
        FileName = fileName;
        FileType = fileType;
        FileSizeBytes = fileData.LongLength;
        FileData = fileData;
        Description = description;
        UploadedByUserId = uploadedByUserId;
        UploadedByUserName = uploadedByUserName;
        UploadedAt = DateTimeOffset.UtcNow;
        IsDeleted = false;
    }

    /// <summary>
    /// Creates and validates a new attachment. Size/emptiness checks are
    /// enforced here as defense-in-depth even though the API layer (Session 4)
    /// also validates before the bytes ever reach this constructor — the
    /// aggregate must never trust its callers to have validated correctly.
    /// </summary>
    public static OpportunityStageAttachment Create(
        TenantId tenantId,
        Guid businessUnitId,
        OpportunityId opportunityId,
        string stage,
        string fileName,
        AttachmentFileType fileType,
        byte[] fileData,
        Guid uploadedByUserId,
        string? uploadedByUserName = null,
        string? description = null)
    {
        if (string.IsNullOrWhiteSpace(stage))
            throw new CrmDomainException("Attachment stage tag is required.");

        if (string.IsNullOrWhiteSpace(fileName))
            throw new CrmDomainException("File name is required.");

        if (fileData is null || fileData.LongLength == 0)
            throw new CrmDomainException($"File '{fileName}' is empty.");

        if (fileData.LongLength > MaxFileSizeBytes)
            throw new CrmDomainException(
                $"File '{fileName}' exceeds the 10MB limit " +
                $"({fileData.LongLength / 1024.0 / 1024.0:N1}MB).");

        var attachment = new OpportunityStageAttachment(
            OpportunityStageAttachmentId.New(),
            tenantId,
            businessUnitId,
            opportunityId,
            stage.Trim(),
            fileName.Trim(),
            fileType,
            fileData,
            uploadedByUserId,
            uploadedByUserName,
            string.IsNullOrWhiteSpace(description) ? null : description.Trim());

        attachment.RaiseDomainEvent(new OpportunityStageAttachmentUploaded(
            attachment.Id.Value,
            tenantId.Value,
            opportunityId.Value,
            businessUnitId,
            attachment.Stage,
            attachment.FileName,
            attachment.FileSizeBytes,
            uploadedByUserId,
            DateTimeOffset.UtcNow));

        return attachment;
    }

    /// <summary>
    /// Soft-deletes the attachment. File bytes are retained in the database
    /// (not purged) — this is a CRM document trail, not a GDPR-scoped record
    /// like the Mobile Extension's BusinessCardScan, so no hard-purge job
    /// is needed. IsDeleted is filtered out of normal list/gate queries by
    /// the repository (Session 2).
    /// </summary>
    public void SoftDelete(Guid deletedByUserId)
    {
        if (IsDeleted)
            throw new CrmDomainException($"Attachment '{Id}' is already deleted.");

        IsDeleted = true;
        DeletedAt = DateTimeOffset.UtcNow;
        DeletedByUserId = deletedByUserId;

        RaiseDomainEvent(new OpportunityStageAttachmentDeleted(
            Id.Value,
            TenantId.Value,
            OpportunityId.Value,
            deletedByUserId,
            DateTimeOffset.UtcNow));
    }
}