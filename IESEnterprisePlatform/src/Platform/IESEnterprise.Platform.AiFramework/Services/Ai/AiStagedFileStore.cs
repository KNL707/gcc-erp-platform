namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// P5-04 — short-lived, tenant-scoped file bytes so LLM tool args never carry base64.
/// UI/API stages the file first; tools only pass fileReferenceId.
/// In-process store (Aspire single-instance / local). Swap for distributed cache later if needed.
/// </summary>
public interface IAiStagedFileStore
{
    AiStagedFileReceipt Stage(Guid tenantId, Guid stagedByUserId, string fileName, string contentType, byte[] data);
    bool TryTake(Guid tenantId, Guid fileReferenceId, out AiStagedFileEntry entry);
    bool TryPeek(Guid tenantId, Guid fileReferenceId, out AiStagedFileMeta meta);
}

public sealed record AiStagedFileReceipt(
    Guid FileReferenceId,
    string FileName,
    string ContentType,
    int SizeBytes,
    DateTimeOffset ExpiresAt);

public sealed record AiStagedFileMeta(
    Guid FileReferenceId,
    string FileName,
    string ContentType,
    int SizeBytes,
    DateTimeOffset ExpiresAt,
    Guid StagedByUserId);

public sealed record AiStagedFileEntry(
    Guid FileReferenceId,
    Guid TenantId,
    Guid StagedByUserId,
    string FileName,
    string ContentType,
    byte[] Data,
    DateTimeOffset ExpiresAt);

public sealed class InMemoryAiStagedFileStore : IAiStagedFileStore
{
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(30);
    public const int MaxBytes = 10 * 1024 * 1024; // match opportunity attachment limit

    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, AiStagedFileEntry> _entries = new();

    public AiStagedFileReceipt Stage(Guid tenantId, Guid stagedByUserId, string fileName, string contentType, byte[] data)
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException("tenantId is required.", nameof(tenantId));
        if (data is null || data.Length == 0)
            throw new ArgumentException("File is empty.", nameof(data));
        if (data.Length > MaxBytes)
            throw new ArgumentException($"File exceeds {MaxBytes} bytes.", nameof(data));
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("fileName is required.", nameof(fileName));

        PurgeExpired();

        var id = Guid.NewGuid();
        var expires = DateTimeOffset.UtcNow.Add(DefaultTtl);
        var entry = new AiStagedFileEntry(
            id, tenantId, stagedByUserId,
            fileName.Trim(),
            string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Trim(),
            data,
            expires);

        _entries[id] = entry;

        return new AiStagedFileReceipt(id, entry.FileName, entry.ContentType, data.Length, expires);
    }

    public bool TryTake(Guid tenantId, Guid fileReferenceId, out AiStagedFileEntry entry)
    {
        entry = null!;
        if (!_entries.TryGetValue(fileReferenceId, out var found))
            return false;
        if (found.TenantId != tenantId)
            return false;
        if (found.ExpiresAt < DateTimeOffset.UtcNow)
        {
            _entries.TryRemove(fileReferenceId, out _);
            return false;
        }

        // Consume once — prevents replay of the same reference.
        if (!_entries.TryRemove(fileReferenceId, out entry))
            return false;
        return true;
    }

    public bool TryPeek(Guid tenantId, Guid fileReferenceId, out AiStagedFileMeta meta)
    {
        meta = null!;
        if (!_entries.TryGetValue(fileReferenceId, out var found))
            return false;
        if (found.TenantId != tenantId)
            return false;
        if (found.ExpiresAt < DateTimeOffset.UtcNow)
        {
            _entries.TryRemove(fileReferenceId, out _);
            return false;
        }

        meta = new AiStagedFileMeta(
            found.FileReferenceId, found.FileName, found.ContentType,
            found.Data.Length, found.ExpiresAt, found.StagedByUserId);
        return true;
    }

    private void PurgeExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var kv in _entries)
        {
            if (kv.Value.ExpiresAt < now)
                _entries.TryRemove(kv.Key, out _);
        }
    }
}
