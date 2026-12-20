using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public sealed record SalesContractId(Guid Value)
{
    public static SalesContractId New() => new(Guid.NewGuid());
    public static SalesContractId From(Guid value) => new(value);
}

public enum SalesContractStatus
{
    Draft = 0,
    Active = 1,
    Expired = 2,
    Cancelled = 3
}

public sealed class SalesContractLine : Entity<Guid>
{
    public string Description { get; private set; } = null!;
    public Guid? ProductId { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public string CurrencyCode { get; private set; } = null!;
    public decimal LineTotal => Math.Round(Quantity * UnitPrice, 4);
    public int SortOrder { get; private set; }

    private SalesContractLine() : base(Guid.NewGuid()) { }

    internal static SalesContractLine Create(
        string description, decimal quantity, decimal unitPrice, string currencyCode,
        Guid? productId = null, int sortOrder = 0)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));
        if (quantity <= 0) throw new SalesDomainException("Line quantity must be positive.");
        if (unitPrice < 0) throw new SalesDomainException("Unit price cannot be negative.");
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new SalesDomainException("Currency must be a 3-letter ISO code.");

        return new SalesContractLine
        {
            Description = description.Trim(),
            ProductId = productId is { } p && p != Guid.Empty ? p : null,
            Quantity = Math.Round(quantity, 4),
            UnitPrice = Math.Round(unitPrice, 4),
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            SortOrder = sortOrder
        };
    }
}

/// <summary>SLS-22 — Sales contract spine. Bound to Customer; optional source Quote.</summary>
public sealed class SalesContract : AggregateRoot<SalesContractId>
{
    private readonly List<SalesContractLine> _lines = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string ContractNumber { get; private set; } = null!;
    public Guid CustomerId { get; private set; }
    public Guid? SourceQuoteId { get; private set; }
    public SalesContractStatus Status { get; private set; }
    public string CurrencyCode { get; private set; } = null!;
    public decimal TotalValue { get; private set; }
    public DateOnly? EffectiveDate { get; private set; }
    public DateOnly? ExpiryDate { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ActivatedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }

    public IReadOnlyCollection<SalesContractLine> Lines => _lines.AsReadOnly();

    private SalesContract() : base(SalesContractId.New()) { }

    public static SalesContract CreateStandalone(
        TenantId tenantId, Guid businessUnitId, string contractNumber, Guid customerId,
        string currencyCode, DateOnly? effectiveDate = null, DateOnly? expiryDate = null, string? notes = null)
    {
        ValidateHeader(businessUnitId, contractNumber, customerId, currencyCode, effectiveDate, expiryDate);
        return new SalesContract
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            ContractNumber = contractNumber.Trim(),
            CustomerId = customerId,
            Status = SalesContractStatus.Draft,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            TotalValue = 0m,
            EffectiveDate = effectiveDate,
            ExpiryDate = expiryDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public static SalesContract CreateFromQuote(
        TenantId tenantId, Guid businessUnitId, string contractNumber, Guid customerId,
        Guid sourceQuoteId, string currencyCode,
        IEnumerable<(string Description, decimal Quantity, decimal UnitPrice, Guid? ProductId)> lines,
        DateOnly? effectiveDate = null, DateOnly? expiryDate = null, string? notes = null)
    {
        if (sourceQuoteId == Guid.Empty)
            throw new ArgumentException("SourceQuoteId is required.", nameof(sourceQuoteId));

        var contract = CreateStandalone(tenantId, businessUnitId, contractNumber, customerId, currencyCode,
            effectiveDate, expiryDate, notes);
        contract.SourceQuoteId = sourceQuoteId;
        var order = 0;
        foreach (var line in lines)
            contract.AddLine(line.Description, line.Quantity, line.UnitPrice, line.ProductId, order++);
        return contract;
    }

    public void AddLine(string description, decimal quantity, decimal unitPrice, Guid? productId = null, int? sortOrder = null)
    {
        EnsureDraft();
        _lines.Add(SalesContractLine.Create(description, quantity, unitPrice, CurrencyCode, productId, sortOrder ?? _lines.Count));
        RecalculateTotal();
    }

    public void ClearLines()
    {
        EnsureDraft();
        _lines.Clear();
        RecalculateTotal();
    }

    public void UpdateTerms(DateOnly? effectiveDate, DateOnly? expiryDate, string? notes)
    {
        EnsureDraft();
        if (effectiveDate is { } ef && expiryDate is { } ex && ex < ef)
            throw new SalesDomainException("ExpiryDate cannot be before EffectiveDate.");
        EffectiveDate = effectiveDate;
        ExpiryDate = expiryDate;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Activate(DateTimeOffset? activatedAt = null)
    {
        if (Status != SalesContractStatus.Draft)
            throw new SalesDomainException($"Only Draft contracts can be activated (current: {Status}).");
        if (CustomerId == Guid.Empty)
            throw new SalesDomainException("CustomerId is required to activate.");
        if (_lines.Count == 0 && TotalValue <= 0)
            throw new SalesDomainException("Add at least one line or a positive total before activating.");

        Status = SalesContractStatus.Active;
        ActivatedAt = activatedAt ?? DateTimeOffset.UtcNow;
        EffectiveDate ??= DateOnly.FromDateTime(ActivatedAt.Value.UtcDateTime);
    }

    public void Cancel(string? reason = null)
    {
        if (Status is SalesContractStatus.Cancelled or SalesContractStatus.Expired)
            throw new SalesDomainException($"Contract is already {Status}.");
        Status = SalesContractStatus.Cancelled;
        CancelledAt = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason))
            Notes = string.IsNullOrWhiteSpace(Notes) ? reason.Trim() : $"{Notes}\nCancelled: {reason.Trim()}";
    }

    public void MarkExpired()
    {
        if (Status != SalesContractStatus.Active)
            throw new SalesDomainException("Only Active contracts can expire.");
        Status = SalesContractStatus.Expired;
    }

    private void RecalculateTotal() => TotalValue = Math.Round(_lines.Sum(l => l.LineTotal), 4);

    private void EnsureDraft()
    {
        if (Status != SalesContractStatus.Draft)
            throw new SalesDomainException("Only Draft contracts can be modified.");
    }

    private static void ValidateHeader(
        Guid businessUnitId, string contractNumber, Guid customerId, string currencyCode,
        DateOnly? effectiveDate, DateOnly? expiryDate)
    {
        if (businessUnitId == Guid.Empty) throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(contractNumber)) throw new ArgumentException("ContractNumber is required.", nameof(contractNumber));
        if (customerId == Guid.Empty) throw new ArgumentException("CustomerId is required.", nameof(customerId));
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new SalesDomainException("Currency must be a 3-letter ISO code.");
        if (effectiveDate is { } ef && expiryDate is { } ex && ex < ef)
            throw new SalesDomainException("ExpiryDate cannot be before EffectiveDate.");
    }
}
