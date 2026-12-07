using Microsoft.Extensions.Caching.Memory;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Attachments;

/// <summary>
/// P5-04: short-lived staged uploads so agents pass an id, not base64 file bytes.
/// In-process only (single Api instance). Replace with blob+DB for multi-instance later.
/// </summary>
public interface IAttachmentStagingStore
{
    Guid Stage(string fileName, string contentType, byte[] data, Guid stagedByUserId, Guid tenantId, Guid businessUnitId);
    AttachmentStagingEntry? TryGet(Guid uploadId);
    bool TryTake(Guid uploadId, out AttachmentStagingEntry? entry);
}

public sealed record AttachmentStagingEntry(
    Guid UploadId,
    string FileName,
    string ContentType,
    byte[] Data,
    Guid StagedByUserId,
    Guid TenantId,
    Guid BusinessUnitId,
    DateTimeOffset StagedAtUtc);

public sealed class AttachmentStagingStore(IMemoryCache cache) : IAttachmentStagingStore
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(30);

    private static string Key(Guid id) => $"crm:attach-stage:{id:N}";

    public Guid Stage(string fileName, string contentType, byte[] data, Guid stagedByUserId, Guid tenantId, Guid businessUnitId)
    {
        if (data.Length == 0)
            throw new InvalidOperationException("Empty file cannot be staged.");
        if (data.Length > 10 * 1024 * 1024)
            throw new InvalidOperationException("File exceeds 10MB staging limit.");

        var id = Guid.NewGuid();
        var entry = new AttachmentStagingEntry(
            id, fileName, contentType, data, stagedByUserId, tenantId, businessUnitId, DateTimeOffset.UtcNow);

        cache.Set(Key(id), entry, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = Ttl,
            Size = Math.Max(1, data.Length / 1024)
        });
        return id;
    }

    public AttachmentStagingEntry? TryGet(Guid uploadId) =>
        cache.TryGetValue(Key(uploadId), out AttachmentStagingEntry? e) ? e : null;

    public bool TryTake(Guid uploadId, out AttachmentStagingEntry? entry)
    {
        entry = TryGet(uploadId);
        if (entry is null) return false;
        cache.Remove(Key(uploadId));
        return true;
    }
}
