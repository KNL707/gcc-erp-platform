using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using System.Numerics;
using System.Security.Cryptography;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// An individual line on a Quote. Owned by Quote — no independent lifecycle.
///
/// PHASE B ADDITIONS — ParentQuoteLineId / QuoteLineGroupId, matching
/// Salesforce CPQ's QuoteLineModel.parentItemKey / parentGroupKey exactly.
/// ParentQuoteLineId is a self-reference within the SAME Quote's _lines
/// collection (not a separate FK table) — a bundle's child components point
/// back at the parent line's Id. QuoteLineGroupId points at a QuoteLineGroup
/// owned by the same Quote (presentation grouping — separate concept from
/// bundle nesting, per the doc's own distinction between parentItemKey and
/// parentGroupKey).
/// </summary>
public sealed partial class QuoteLine : Entity<Guid>
{
    public string Description { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal => Quantity * UnitPrice;

    public Guid? ProductId { get; private set; }
    public string? AppliedPricingMethod { get; private set; }
    public Guid? PriceBookEntryId { get; private set; }
    public decimal? ListUnitPrice { get; private set; }

    /// <summary>Immutable VAT snapshot fields at write time (ADR-022 / Rule 5.50). All null until tax is applied.</summary>
    public decimal? TaxRate { get; private set; }
    public string? TaxJurisdiction { get; private set; }
    public VatCategory? TaxVatCategory { get; private set; }
    public bool? TaxIsInclusive { get; private set; }
    public TaxRoundingMethod? TaxRoundingMethod { get; private set; }
    public decimal? TaxAmount { get; private set; }

    /// <summary>Domain view of persisted tax columns (not mapped separately).</summary>
    public TaxSnapshot? TaxSnapshot =>
        TaxRate is null || TaxJurisdiction is null || TaxVatCategory is null
            || TaxIsInclusive is null || TaxRoundingMethod is null || TaxAmount is null
            ? null
            : new TaxSnapshot(
                TaxRate.Value, TaxJurisdiction, TaxVatCategory.Value,
                TaxIsInclusive.Value, TaxRoundingMethod.Value, TaxAmount.Value);

    // PHASE B
    public Guid? ParentQuoteLineId { get; private set; }
    public Guid? QuoteLineGroupId { get; private set; }


    private QuoteLine() : base(Guid.NewGuid()) { }

    // Original manual-price constructor — UNCHANGED, still used by AddLine().
    internal QuoteLine(Guid id, string description, int quantity, decimal unitPrice)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Line description is required.", nameof(description));
        if (quantity < 1)
            throw new ArgumentException("Quantity must be at least 1.", nameof(quantity));
        if (unitPrice < 0)
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));

        Description = description.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    // CPQ-aware constructor (Session 2/4) — UNCHANGED signature, still used
    // by AddPricedLine() for non-bundle lines.
    internal QuoteLine(
        Guid id, string description, int quantity, decimal unitPrice,
        Guid? productId, string? appliedPricingMethod, Guid? priceBookEntryId,
        decimal? listUnitPrice)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Line description is required.", nameof(description));
        if (quantity < 1)
            throw new ArgumentException("Quantity must be at least 1.", nameof(quantity));
        if (unitPrice < 0)
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));

        Description = description.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
        ProductId = productId;
        AppliedPricingMethod = appliedPricingMethod;
        PriceBookEntryId = priceBookEntryId;
        ListUnitPrice = listUnitPrice;
    }
    internal void UpdateQuantity(int quantity)
    {
        if (quantity < 1)
            throw new ArgumentException("Quantity must be at least 1.", nameof(quantity));
        Quantity = quantity;
    }

    internal void ApplyTaxSnapshot(TaxSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        TaxRate = snapshot.Rate;
        TaxJurisdiction = snapshot.Jurisdiction;
        TaxVatCategory = snapshot.VatCategory;
        TaxIsInclusive = snapshot.IsTaxInclusive;
        TaxRoundingMethod = snapshot.RoundingMethod;
        TaxAmount = snapshot.TaxAmount;
    }

    // PHASE B — bundle-aware constructor. Used ONLY by Quote.AddPricedLine()
    // when parentQuoteLineId/quoteLineGroupId are supplied. Two more trailing
    // params than the constructor above — additive, rule 5.24.
    internal QuoteLine(
        Guid id, string description, int quantity, decimal unitPrice,
        Guid? productId, string? appliedPricingMethod, Guid? priceBookEntryId,
        decimal? listUnitPrice, Guid? parentQuoteLineId, Guid? quoteLineGroupId)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Line description is required.", nameof(description));
        if (quantity < 1)
            throw new ArgumentException("Quantity must be at least 1.", nameof(quantity));
        if (unitPrice < 0)
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));

        Description = description.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
        ProductId = productId;
        AppliedPricingMethod = appliedPricingMethod;
        PriceBookEntryId = priceBookEntryId;
        ListUnitPrice = listUnitPrice;
        ParentQuoteLineId = parentQuoteLineId;
        QuoteLineGroupId = quoteLineGroupId;
    }

}

/// <summary>
/// A presentation grouping of quote lines — e.g. "Hardware" / "Support" —
/// matching Salesforce's QuoteLineGroupModel. DISTINCT from bundle nesting
/// (ParentQuoteLineId): a group is a display/organizational concept; a
/// bundle parent/child relationship is a pricing/composition concept. A
/// line can belong to a group AND be a bundle child at the same time.
/// Owned by Quote — no independent lifecycle, no repository of its own.
/// </summary>
public sealed class QuoteLineGroup : Entity<Guid>
{
    public string Name { get; private set; } = null!;
    public int SortOrder { get; private set; }

    private QuoteLineGroup() : base(Guid.NewGuid()) { }

    internal QuoteLineGroup(Guid id, string name, int sortOrder) : base(id)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("QuoteLineGroup name is required.", nameof(name));

        Name = name.Trim();
        SortOrder = sortOrder;
    }
}

/// <summary>
/// Immutable audit record written when a Quote is approved. Unchanged.
/// </summary>
public sealed class QuoteApprovalAudit
{
    public Guid ApproverId { get; private set; }
    public string ApproverName { get; private set; } = null!;
    public string ApproverRole { get; private set; } = null!;
    public decimal MaxDiscountPercent { get; private set; }
    public DateTimeOffset ApprovedAt { get; private set; }
    public bool? TriggeredByDiscountThreshold { get; private set; }
    public string? RequiredApproverRole { get; private set; }

    private QuoteApprovalAudit() { }

    internal QuoteApprovalAudit(
        Guid approverId,
        string approverName,
        string approverRole,
        decimal maxDiscountPercent,
        DateTimeOffset approvedAt,
        bool? triggeredByDiscountThreshold = null,
        string? requiredApproverRole = null)
    {
        ApproverId = approverId;
        ApproverName = approverName;
        ApproverRole = approverRole;
        MaxDiscountPercent = maxDiscountPercent;
        ApprovedAt = approvedAt;
        TriggeredByDiscountThreshold = triggeredByDiscountThreshold;
        RequiredApproverRole = requiredApproverRole;
    }
}

/// <summary>
/// A formal price proposal issued against a CRM Opportunity.
///
/// Header fields (Phase A) + bundle nesting / groups (Phase B) — see
/// QuoteLine / QuoteLineGroup remarks for the CPQ-model mapping.
///
/// Lifecycle:  Draft → Issued → Accepted
///                           → Rejected
///             Any open status → Expired
/// </summary>
public sealed partial class Quote : AggregateRoot<QuoteId>
{
    private readonly List<QuoteLine> _lines = [];
    private readonly List<QuoteLineGroup> _groups = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid? OpportunityId { get; private set; }
    public Guid BusinessUnitId { get; private set; }
    public string QuoteNumber { get; private set; } = null!;
    public QuoteStatus Status { get; private set; }
    public DateOnly ValidUntil { get; private set; }
    public string? Notes { get; private set; }

    public Guid? AccountId { get; private set; }
    public Guid? ContactId { get; private set; }
    /// <summary>SLS-15B-2 — optional link to Sales Customer master.</summary>
    public Guid? CustomerId { get; private set; }
    public Guid? SalesRepUserId { get; private set; }
    public decimal? AdditionalDiscountPercent { get; private set; }
    public decimal? MarkupPercent { get; private set; }
    public Guid? PriceBookId { get; private set; }

    /// <summary>ISO 4217 quote currency (ADR-022). Nullable for legacy quotes.</summary>
    public string? BaseCurrencyCode { get; private set; }

    /// <summary>FX rate from base currency to reporting currency at write time. Nullable until set.</summary>
    public decimal? ExchangeRate { get; private set; }

    // FIXED — was `_lines.Sum(l => l.LineTotal)`, which summed EVERY line
    // including bundle-component children. A bundle's own line already
    // represents its components' combined value (RollUpPricingBehavior.Sum
    // computes the parent's price FROM its children at add-time); summing
    // the children again on top of that double-counted them. Child lines
    // (ParentQuoteLineId is not null) are informational breakdown display
    // only — see QuoteWorkspace.razor's row-expand — and must never
    // separately contribute to the quote total, regardless of
    // RollUpPricingBehavior (Sum vs ParentPriceOnly). Confirmed real bug via
    // a live quote: bundle £10,500 (= its two children summed) + those same
    // two children (£7,000 + £3,500) again = £21,000 shown instead of the
    // correct £10,500.


    /// <summary>Unguessable token for buyer-facing public link (SLS-09 / ADR-024).</summary>
    public string? PublicAccessToken { get; private set; }

    /// <summary>When the public token was last minted. Null if never issued publicly.</summary>
    public DateTimeOffset? PublicAccessTokenIssuedAt { get; private set; }

    public decimal TotalAmount => _lines.Where(l => l.ParentQuoteLineId is null).Sum(l => l.LineTotal);

    public decimal CustomerTotal
    {
        get
        {
            var afterDiscount = TotalAmount * (1m - (AdditionalDiscountPercent ?? 0m) / 100m);
            var afterMarkup = afterDiscount * (1m + (MarkupPercent ?? 0m) / 100m);
            return afterMarkup;
        }
    }

    public IReadOnlyList<QuoteLine> Lines => _lines.AsReadOnly();
    public IReadOnlyList<QuoteLineGroup> Groups => _groups.AsReadOnly();
    public QuoteApprovalAudit? ApprovalAudit { get; private set; }

    public decimal TotalDiscountPercent
    {
        get
        {
            // FIXED — filtered to top-level lines only, same reasoning as
            // TotalAmount above. Without this, cpqActualTotal (the
            // numerator here) would still include bundle-component children
            // while TotalAmount (used as the denominator two lines below)
            // no longer does — an inconsistent ratio, not just a display
            // bug, since it directly feeds a discount-percent calculation.
            var cpqLines = _lines.Where(l => l.ParentQuoteLineId is null && l.ListUnitPrice.HasValue).ToList();
            if (cpqLines.Count == 0) return 0m;

            var listTotal = cpqLines.Sum(l => l.ListUnitPrice!.Value * l.Quantity);
            if (listTotal == 0m) return 0m;

            var cpqActualTotal = cpqLines.Sum(l => l.UnitPrice * l.Quantity);
            var cpqShareOfCustomerTotal = TotalAmount == 0m
                ? 0m
                : CustomerTotal * (cpqActualTotal / TotalAmount);

            return Math.Round((1m - (cpqShareOfCustomerTotal / listTotal)) * 100m, 2);
        }
    }

    private Quote() : base(new QuoteId(Guid.NewGuid())) { }

    private Quote(
        QuoteId id,
        TenantId tenantId,
        Guid? opportunityId,
        Guid businessUnitId,
        string quoteNumber,
        DateOnly validUntil,
        string? notes) : base(id)
    {
        TenantId = tenantId;
        OpportunityId = opportunityId;
        BusinessUnitId = businessUnitId;
        QuoteNumber = quoteNumber;
        Status = QuoteStatus.Draft;
        ValidUntil = validUntil;
        Notes = notes;
    }

    public static Quote Create(
        TenantId tenantId,
        Guid? opportunityId,
        Guid businessUnitId,
        string quoteNumber,
        DateOnly validUntil,
        string? notes = null,
        Guid? accountId = null,
        Guid? contactId = null,
        Guid? salesRepUserId = null,
        Guid? priceBookId = null,
        string? numberBase = null,
        string? revisionLabel = null)
    {
        // null = deliberately standalone (no linked Opportunity). Guid.Empty
        // is still rejected — that's a caller bug, not a standalone quote,
        // same distinction CloneFrom relies on.
        if (opportunityId == Guid.Empty)
            throw new ArgumentException(
                "OpportunityId cannot be Guid.Empty — pass null for a standalone Quote with no linked Opportunity.",
                nameof(opportunityId));
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(quoteNumber))
            throw new ArgumentException("QuoteNumber is required.", nameof(quoteNumber));

        var quote = new Quote(
        QuoteId.New(), tenantId, opportunityId, businessUnitId,
        quoteNumber.Trim(), validUntil, notes?.Trim())
        {
            AccountId = accountId,
            ContactId = contactId,
            SalesRepUserId = salesRepUserId,
            PriceBookId = priceBookId
        };

        // QuoteCreated's own field is still plain Guid (that event record
        // wasn't part of the files reviewed for this change) — coerced to
        // Guid.Empty here rather than assumed nullable, same approach used
        // in CloneFrom below.
        quote.RaiseDomainEvent(new QuoteCreated(
            quote.Id.Value, tenantId.Value, businessUnitId,
            opportunityId ?? Guid.Empty, quoteNumber, DateTimeOffset.UtcNow));

        return quote;
    }

    /// <summary>
    /// Session 1 (Quote Workspace Redesign) — clones a Quote's header, lines,
    /// and groups into a brand-new Draft Quote. Mirrors Product.CloneFrom's
    /// role as a domain-owned factory rather than something reconstructed in
    /// the Application layer — cloning rules belong to the aggregate.
    ///
    /// Always resets Status to Draft regardless of the source's status.
    /// ApprovalAudit is never copied — a clone has not been approved.
    /// Bundle parent/child relationships (ParentQuoteLineId) and group
    /// membership (QuoteLineGroupId) are preserved by mapping old Ids to the
    /// newly-generated ones as lines/groups are re-added. Relies on the
    /// domain's own single-level-nesting invariant (see RemoveLine remarks)
    /// — parents are always added before children.
    /// </summary>

    public string? NumberBase { get; private set; }
    public string? RevisionLabel { get; private set; }
    public static Quote CloneFrom(Quote source, string? newQuoteNumber = null)
    {
        string quoteNumber;
        string? numberBase = null;
        string? revisionLabel = null;

        if (newQuoteNumber is not null)
        {
            quoteNumber = newQuoteNumber.Trim();
        }
        else if (source.NumberBase is not null)
        {
            revisionLabel = NextRevisionLabel(source.RevisionLabel);
            numberBase = source.NumberBase;
            quoteNumber = numberBase + revisionLabel;
        }
        else
        {
            quoteNumber = $"{source.QuoteNumber}-COPY"; // legacy quotes predating server-side numbering
        }

        var clone = new Quote(
            QuoteId.New(), source.TenantId, source.OpportunityId, source.BusinessUnitId,
            quoteNumber, source.ValidUntil, source.Notes)
        {
            AccountId = source.AccountId,
            ContactId = source.ContactId,
            SalesRepUserId = source.SalesRepUserId,
            AdditionalDiscountPercent = source.AdditionalDiscountPercent,
            MarkupPercent = source.MarkupPercent,
            NumberBase = numberBase,
            RevisionLabel = revisionLabel
        };

        // Groups first — map source group Id -> new group Id.
        var groupIdMap = new Dictionary<Guid, Guid>();
        foreach (var group in source.Groups)
        {
            var newGroup = clone.AddGroup(group.Name, group.SortOrder);
            groupIdMap[group.Id] = newGroup.Id;
        }

        // Bundle parents (and plain manual/CPQ lines) before children, so
        // ParentQuoteLineId can be remapped when children are added.
        var lineIdMap = new Dictionary<Guid, Guid>();

        foreach (var line in source.Lines.Where(l => l.ParentQuoteLineId is null))
        {
            Guid? newGroupId = line.QuoteLineGroupId is Guid gid && groupIdMap.TryGetValue(gid, out var mappedGroup)
                ? mappedGroup
                : null;

            Guid newLineId;
            if (line.ProductId is null)
            {
                // Manual line — no pricing/bundle metadata to carry over.
                clone.AddLine(line.Description, line.Quantity, line.UnitPrice);
                newLineId = clone.Lines[^1].Id;
            }
            else
            {
                newLineId = clone.AddBundleAwareLine(
                    line.Description, line.Quantity, line.UnitPrice,
                    line.ProductId.Value,
                    line.AppliedPricingMethod ?? string.Empty,
                    line.PriceBookEntryId ?? Guid.Empty,
                    line.ListUnitPrice ?? line.UnitPrice,
                    parentQuoteLineId: null,
                    quoteLineGroupId: newGroupId);
            }

            lineIdMap[line.Id] = newLineId;
        }

        foreach (var child in source.Lines.Where(l => l.ParentQuoteLineId is not null))
        {
            Guid? newGroupId = child.QuoteLineGroupId is Guid gid && groupIdMap.TryGetValue(gid, out var mappedGroup)
                ? mappedGroup
                : null;

            // Parent must already be cloned above — if it isn't in the map,
            // the source data itself violates the parent-before-child
            // invariant this aggregate otherwise enforces. Fail loudly
            // rather than silently dropping the child line.
            if (!lineIdMap.TryGetValue(child.ParentQuoteLineId!.Value, out var newParentId))
                throw new SalesDomainException(
                    $"Quote '{source.Id.Value}' line '{child.Id}' references parent " +
                    $"'{child.ParentQuoteLineId}' which was not found among the Quote's own lines.");

            clone.AddBundleAwareLine(
                child.Description, child.Quantity, child.UnitPrice,
                child.ProductId ?? Guid.Empty,
                child.AppliedPricingMethod ?? string.Empty,
                child.PriceBookEntryId ?? Guid.Empty,
                child.ListUnitPrice ?? child.UnitPrice,
                parentQuoteLineId: newParentId,
                quoteLineGroupId: newGroupId);
        }

        clone.RaiseDomainEvent(new QuoteCreated(
            clone.Id.Value, source.TenantId.Value, source.BusinessUnitId,
            source.OpportunityId ?? Guid.Empty, quoteNumber, DateTimeOffset.UtcNow));

        return clone;
    }

    /// <summary>
    /// Clone-lineage: O -> C1 -> C2 -> C3... A null/unrecognized label is
    /// treated as "O" defensively (should not happen once RevisionLabel is
    /// populated at creation).
    /// </summary>
    private static string NextRevisionLabel(string? currentLabel)
    {
        if (string.IsNullOrWhiteSpace(currentLabel) || currentLabel == "O")
            return "C1";
        if (currentLabel.StartsWith('C') && int.TryParse(currentLabel.AsSpan(1), out var n))
            return $"C{n + 1}";
        return "C1";
    }
    // Replaces the retry-loop's use of Renumber() for duplicate-key collisions —
    // Renumber() alone left NumberBase/RevisionLabel stale after a forced
    // rename. Should be exceedingly rare now that generation is atomic
    // upstream; this is defense-in-depth, not the primary mechanism anymore.
    public void ForceRenumberOnConflict(string uniqueSuffix)
    {
        QuoteNumber = $"{NumberBase ?? QuoteNumber}{uniqueSuffix}".Trim();
        NumberBase = null;
        RevisionLabel = null;
    }

    public void UpdateHeaderDetails(
        Guid? accountId = null,
        Guid? contactId = null,
        Guid? salesRepUserId = null,
        decimal? additionalDiscountPercent = null,
        decimal? markupPercent = null)
    {
        EnsureEditable();

        if (additionalDiscountPercent is decimal adp && (adp < 0 || adp > 100))
            throw new SalesDomainException("AdditionalDiscountPercent must be between 0 and 100.");
        if (markupPercent is decimal mp && mp < 0)
            throw new SalesDomainException("MarkupPercent cannot be negative.");

        AccountId = accountId;
        ContactId = contactId;
        SalesRepUserId = salesRepUserId;
        AdditionalDiscountPercent = additionalDiscountPercent;
        MarkupPercent = markupPercent;
    }

    // Add near UpdateNotes()
    public void Renumber(string newQuoteNumber)
    {
        if (string.IsNullOrWhiteSpace(newQuoteNumber))
            throw new ArgumentException("QuoteNumber is required.", nameof(newQuoteNumber));
        QuoteNumber = newQuoteNumber.Trim();
    }

    /// <summary>
    /// Updates free-text Notes on the Quote. Informational field only — no
    /// domain event raised, same rationale as AdditionalDiscountPercent/
    /// MarkupPercent in UpdateHeaderDetails (working data, not a lifecycle
    /// transition).
    /// </summary>
    public void UpdateNotes(string? notes)
    {
        EnsureEditable();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void AddLine(string description, int quantity, decimal unitPrice)
    {
        EnsureEditable();
        _lines.Add(new QuoteLine(Guid.NewGuid(), description, quantity, unitPrice));
    }

    /// <summary>
    /// Non-bundle CPQ line — UNCHANGED signature from Session 4. Still used
    /// by AddQuoteLineHandler for single-product lines.
    /// </summary>
    public void AddPricedLine(
        string description, int quantity, decimal unitPrice,
        Guid productId, string appliedPricingMethod, Guid priceBookEntryId,
        decimal listUnitPrice)
    {
        EnsureEditable();
        _lines.Add(new QuoteLine(
            Guid.NewGuid(), description, quantity, unitPrice,
            productId, appliedPricingMethod, priceBookEntryId, listUnitPrice));
    }
    /// <summary>
    /// Sets the Quote's header-level Price Book. Can be changed freely until the
    /// first line is added — once any line exists, it's locked (rule: "restrict
    /// user from selecting a different price book" — enforced here, not just in
    /// the UI, so a direct API call can't bypass it either).
    /// </summary>
    /// <summary>SLS-15B-2 — link commercial customer (does not clear AccountId).</summary>
    public void AssignCustomer(Guid customerId)
    {
        if (customerId == Guid.Empty)
            throw new ArgumentException("CustomerId is required.", nameof(customerId));
        CustomerId = customerId;
    }

    public void SetPriceBook(Guid priceBookId)
    {
        EnsureEditable();
        if (priceBookId == Guid.Empty)
            throw new ArgumentException("PriceBookId cannot be empty.", nameof(priceBookId));
        if (_lines.Any())
            throw new SalesDomainException(
                "Cannot change the Price Book after lines have been added to this Quote. Remove all lines first.");

        PriceBookId = priceBookId;
    }

    /// <summary>
    /// Sets quote currency and optional FX rate (ADR-022). Draft only.
    /// </summary>
    public void SetCurrencyContext(string baseCurrencyCode, decimal? exchangeRate = null)
    {
        EnsureEditable();
        if (string.IsNullOrWhiteSpace(baseCurrencyCode))
            throw new ArgumentException("Base currency code is required.", nameof(baseCurrencyCode));
        var upper = baseCurrencyCode.Trim().ToUpperInvariant();
        // Validate via Money scale map (throws if unsupported).
        _ = Money.ScaleFor(upper);
        if (exchangeRate is < 0)
            throw new ArgumentOutOfRangeException(nameof(exchangeRate), "Exchange rate cannot be negative.");
        BaseCurrencyCode = upper;
        ExchangeRate = exchangeRate;
    }

    /// <summary>
    /// PHASE B — bundle-aware line addition. Returns the new line's Id so
    /// the caller (AddBundleToQuoteCommand's handler) can use it as
    /// parentQuoteLineId for the bundle's child lines in the SAME call.
    /// </summary>
    public Guid AddBundleAwareLine(
        string description, int quantity, decimal unitPrice,
        Guid productId, string appliedPricingMethod, Guid priceBookEntryId,
        decimal listUnitPrice,
        Guid? parentQuoteLineId = null,
        Guid? quoteLineGroupId = null)
    {
        EnsureEditable();

        if (parentQuoteLineId is Guid pql && !_lines.Any(l => l.Id == pql))
            throw new SalesDomainException(
                $"ParentQuoteLineId '{pql}' does not reference an existing line on this Quote.");
        if (quoteLineGroupId is Guid qlg && !_groups.Any(g => g.Id == qlg))
            throw new SalesDomainException(
                $"QuoteLineGroupId '{qlg}' does not reference an existing group on this Quote.");

        var line = new QuoteLine(
            Guid.NewGuid(), description, quantity, unitPrice,
            productId, appliedPricingMethod, priceBookEntryId, listUnitPrice,
            parentQuoteLineId, quoteLineGroupId);

        _lines.Add(line);
        return line.Id;
    }

    /// <summary>
    /// Removes a bundle child line, or an entire bundle (parent + all its
    /// children) if the given line has no parent itself. Does NOT cascade
    /// into further nesting levels beyond one (Salesforce's own model is
    /// effectively flat parent->children, no grandchildren for standard
    /// bundles) — flag if multi-level nesting is actually needed.
    /// </summary>
    public void RemoveLine(Guid lineId)
    {
        EnsureEditable();
        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new SalesDomainException($"Line '{lineId}' was not found on this Quote.");

        if (line.ParentQuoteLineId is null)
        {
            // Removing a bundle parent removes its children too.
            var children = _lines.Where(l => l.ParentQuoteLineId == lineId).ToList();
            foreach (var child in children) _lines.Remove(child);
        }

        _lines.Remove(line);
    }
    public void UpdateLineQuantity(Guid lineId, int quantity)
    {
        EnsureEditable();
        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new SalesDomainException($"Line '{lineId}' was not found on this Quote.");

        line.UpdateQuantity(quantity);
    }
    public QuoteLineGroup AddGroup(string name, int sortOrder = 0)
    {
        EnsureEditable();
        var group = new QuoteLineGroup(Guid.NewGuid(), name, sortOrder);
        _groups.Add(group);
        return group;
    }

    public void Issue()
    {
        EnsureEditable();
        if (!_lines.Any())
            throw new SalesDomainException("Cannot issue a Quote with no lines.");

        Status = QuoteStatus.Issued;
        MintPublicAccessToken();

        RaiseDomainEvent(new QuoteIssued(
            Id.Value, TenantId.Value, OpportunityId ?? Guid.Empty,
            TotalAmount, DateTimeOffset.UtcNow));
    }

    /// <summary>Rotates the public buyer token. Call from Issue or explicit “resend link”.</summary>
    public string MintPublicAccessToken()
    {
        // 32 bytes → 43 char base64url; not a secret hash store in v1 (token IS the capability)
        var bytes = RandomNumberGenerator.GetBytes(32);
        PublicAccessToken = Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        PublicAccessTokenIssuedAt = DateTimeOffset.UtcNow;

        return PublicAccessToken;
    }

    /// <summary>
    /// Buyer accept via public link (SLS-09). No internal discount-role check —
    /// that was enforced when the quote was Issued / internally approved for issue.
    /// </summary>
    public void AcceptAsBuyer(string buyerDisplayName)
    {
        if (Status != QuoteStatus.Issued)
            throw new SalesDomainException(
                $"Only an Issued Quote can be Accepted. Current status: {Status}.");

        if (ValidUntil < DateOnly.FromDateTime(DateTime.UtcNow))
            throw new SalesDomainException("This quote has passed its ValidUntil date.");

        var name = string.IsNullOrWhiteSpace(buyerDisplayName) ? "Buyer" : buyerDisplayName.Trim();

        Status = QuoteStatus.Accepted;
        ApprovalAudit = new QuoteApprovalAudit(
            approverId: Guid.Empty,
            approverName: name,
            approverRole: "Buyer",
            maxDiscountPercent: TotalDiscountPercent,
            approvedAt: DateTimeOffset.UtcNow,
            triggeredByDiscountThreshold: false,
            requiredApproverRole: "Buyer");

        RaiseDomainEvent(new QuoteAccepted(
            Id.Value, TenantId.Value, OpportunityId ?? Guid.Empty,
            TotalAmount, DateTimeOffset.UtcNow));
    }

    /// <summary>Buyer reject via public link.</summary>
    public void RejectAsBuyer(string reason)
    {
        if (Status != QuoteStatus.Issued)
            throw new SalesDomainException(
                $"Only an Issued Quote can be Rejected. Current status: {Status}.");

        var r = string.IsNullOrWhiteSpace(reason) ? "Declined by buyer" : reason.Trim();
        Status = QuoteStatus.Rejected;
        RaiseDomainEvent(new QuoteRejected(
            Id.Value, TenantId.Value, OpportunityId ?? Guid.Empty,
            r, DateTimeOffset.UtcNow));
    }

    public void Approve(
        Guid approverId,
        string approverName,
        string approverRole,
        decimal maxDiscountPercent,
        bool triggeredByDiscountThreshold,
        string requiredApproverRole)
    {
        if (Status != QuoteStatus.Issued)
            throw new SalesDomainException(
                $"Only an Issued Quote can be Accepted. Current status: {Status}.");

        Status = QuoteStatus.Accepted;

        ApprovalAudit = new QuoteApprovalAudit(
            approverId, approverName, approverRole, maxDiscountPercent,
            DateTimeOffset.UtcNow, triggeredByDiscountThreshold, requiredApproverRole);

        RaiseDomainEvent(new QuoteAccepted(
            Id.Value, TenantId.Value, OpportunityId ?? Guid.Empty,
            TotalAmount, DateTimeOffset.UtcNow));
    }

    public void Reject(string reason)
    {
        if (Status != QuoteStatus.Issued)
            throw new SalesDomainException(
                $"Only an Issued Quote can be Rejected. Current status: {Status}.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        Status = QuoteStatus.Rejected;
        RaiseDomainEvent(new QuoteRejected(
            Id.Value, TenantId.Value, OpportunityId ?? Guid.Empty,
            reason.Trim(), DateTimeOffset.UtcNow));
    }

    public void Expire()
    {
        if (Status is QuoteStatus.Accepted or QuoteStatus.Expired) return;
        Status = QuoteStatus.Expired;
    }

    private void EnsureEditable()
    {
        if (Status != QuoteStatus.Draft)
            throw new SalesDomainException(
                $"Quote cannot be modified in status: {Status}.");
    }
}