using IESEnterprise.EnterpriseStructure.Domain.DomainEvents;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Domain.Aggregates;

public sealed record DocumentNumberingConfigId(Guid Value)
{
    public static DocumentNumberingConfigId New() => new(Guid.NewGuid());
}

public sealed class DocumentNumberingConfig : AggregateRoot<DocumentNumberingConfigId>
{
    public TenantId TenantId { get; private set; } = null!;
    public DocumentType DocumentType { get; private set; }
    public string Prefix { get; private set; } = null!;
    public string PatternTokensCsv { get; private set; } = null!;
    public string Delimiter { get; private set; } = "-";
    public int PaddingDigits { get; private set; } = 5;
    public long NextSequenceValue { get; private set; }
    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyList<DocumentNumberToken> Pattern =>
        PatternTokensCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => Enum.Parse<DocumentNumberToken>(t))
            .ToList();

    private DocumentNumberingConfig() : base(new DocumentNumberingConfigId(Guid.NewGuid())) { }

    public static DocumentNumberingConfig Create(
        TenantId tenantId,
        DocumentType documentType,
        string prefix,
        IReadOnlyList<DocumentNumberToken> patternTokens,
        string delimiter,
        int paddingDigits,
        long startingNumber)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Prefix is required.", nameof(prefix));
        if (paddingDigits is < 1 or > 10)
            throw new ArgumentException("PaddingDigits must be between 1 and 10.", nameof(paddingDigits));
        if (startingNumber < 0)
            throw new ArgumentException("StartingNumber cannot be negative.", nameof(startingNumber));

        var config = new DocumentNumberingConfig
        {
            Id = DocumentNumberingConfigId.New(),
            TenantId = tenantId,
            DocumentType = documentType,
            Prefix = prefix.Trim().ToUpperInvariant(),
            Delimiter = delimiter ?? "-",
            PaddingDigits = paddingDigits,
            NextSequenceValue = startingNumber
        };
        config.SetPattern(patternTokens);

        config.RaiseDomainEvent(new DocumentNumberingConfigCreated(
            config.Id.Value, tenantId.Value, documentType.ToString(), DateTimeOffset.UtcNow));

        return config;
    }

    public void UpdateSettings(
        string prefix, IReadOnlyList<DocumentNumberToken> patternTokens,
        string delimiter, int paddingDigits)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Prefix is required.", nameof(prefix));
        if (paddingDigits is < 1 or > 10)
            throw new ArgumentException("PaddingDigits must be between 1 and 10.", nameof(paddingDigits));

        Prefix = prefix.Trim().ToUpperInvariant();
        Delimiter = delimiter ?? "-";
        PaddingDigits = paddingDigits;
        SetPattern(patternTokens);
    }

    private void SetPattern(IReadOnlyList<DocumentNumberToken> tokens)
    {
        if (tokens is null || tokens.Count == 0)
            throw new ArgumentException("Pattern must contain at least one token.", nameof(tokens));
        if (tokens.Count(t => t == DocumentNumberToken.Sequence) != 1)
            throw new ArgumentException("Pattern must contain exactly one Sequence token.", nameof(tokens));

        var revIndex = tokens.ToList().IndexOf(DocumentNumberToken.Revision);
        if (revIndex >= 0 && revIndex != tokens.Count - 1)
            throw new ArgumentException(
                "The Revision token, if used, must be the last token in the pattern.", nameof(tokens));

        PatternTokensCsv = string.Join(",", tokens.Select(t => t.ToString()));
    }

    public (string NumberBase, string RevisionLabel, string FullNumber) ReserveNext(string? clientCode)
    {
        var reserved = NextSequenceValue;
        NextSequenceValue++;

        var now = DateTimeOffset.UtcNow;
        var parts = new List<string>();

        foreach (var token in Pattern.Where(t => t != DocumentNumberToken.Revision))
        {
            parts.Add(token switch
            {
                DocumentNumberToken.Type => Prefix,
                DocumentNumberToken.ClientCode => string.IsNullOrWhiteSpace(clientCode) ? "GEN" : clientCode,
                DocumentNumberToken.Year => now.Year.ToString("0000"),
                DocumentNumberToken.Month => now.Month.ToString("00"),
                DocumentNumberToken.Sequence => reserved.ToString(new string('0', PaddingDigits)),
                _ => throw new InvalidOperationException($"Unhandled token '{token}'.")
            });
        }

        var numberBase = string.Join(Delimiter, parts) + Delimiter;
        const string revisionLabel = "O";
        return (numberBase, revisionLabel, numberBase + revisionLabel);
    }
}