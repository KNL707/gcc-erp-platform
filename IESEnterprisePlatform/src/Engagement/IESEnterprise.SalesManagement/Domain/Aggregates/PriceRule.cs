using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// One condition within a PriceRule — a simple field/operator/value triple,
/// e.g. ("Account.Industry", Equals, "Healthcare").
///
/// DELIBERATELY simple key-value evaluation, not a cross-context EF query
/// (rule 5.26): PriceRule never fetches Account/Quote data itself. The
/// caller (handler) supplies a flat Dictionary&lt;string,string&gt; of
/// already-resolved field values — built the same way LeadsPipeline.razor
/// builds its Account-name lookup dictionary, just server-side here instead
/// of in Blazor. FieldName is a plain string key into that dictionary
/// (e.g. "Account.Industry", "Product.Id", "Quote.OpportunityId") — the
/// caller decides what keys it populates; PriceRule has no knowledge of
/// where a field actually comes from.
/// </summary>
public sealed class PriceRuleCondition : Entity<PriceRuleConditionId>
{
    public string FieldName { get; private set; } = null!;
    public PriceRuleOperator Operator { get; private set; }
    public string Value { get; private set; } = null!;

    private PriceRuleCondition() : base(PriceRuleConditionId.New()) { }

    internal static PriceRuleCondition Create(
        string fieldName, PriceRuleOperator @operator, string value)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
            throw new SalesDomainException("PriceRuleCondition FieldName is required.");
        if (string.IsNullOrWhiteSpace(value))
            throw new SalesDomainException("PriceRuleCondition Value is required.");

        return new PriceRuleCondition
        {
            FieldName = fieldName.Trim(),
            Operator = @operator,
            Value = value.Trim()
        };
    }

    /// <summary>
    /// Pure evaluation against a caller-supplied field dictionary. Missing
    /// key = condition does not match (fail-closed, not fail-open — a rule
    /// with a condition on data the caller didn't supply should never
    /// silently apply).
    /// </summary>
    public bool Matches(IReadOnlyDictionary<string, string> fields)
    {
        if (!fields.TryGetValue(FieldName, out var actual))
            return false;

        return Operator switch
        {
            PriceRuleOperator.Equals => string.Equals(actual, Value, StringComparison.OrdinalIgnoreCase),
            PriceRuleOperator.NotEquals => !string.Equals(actual, Value, StringComparison.OrdinalIgnoreCase),
            PriceRuleOperator.Contains => actual.Contains(Value, StringComparison.OrdinalIgnoreCase),
            PriceRuleOperator.GreaterThan => CompareNumeric(actual, Value) > 0,
            PriceRuleOperator.LessThan => CompareNumeric(actual, Value) < 0,
            _ => false
        };
    }

    private static int CompareNumeric(string actual, string value)
    {
        // Fail-closed: non-numeric comparison on a numeric operator never matches.
        if (!decimal.TryParse(actual, out var a) || !decimal.TryParse(value, out var v))
            return 0;
        return a.CompareTo(v);
    }
}

/// <summary>
/// A conditional pricing adjustment — "if these conditions all match, apply
/// this discount%". Evaluated by PricingEngine (Session 2/3 integration)
/// AFTER the base PricingMethod strategy runs, BEFORE any manual override
/// (ADR-015 discount-authority check still applies to whatever the salesperson
/// does on TOP of what a PriceRule already applied — a rule-applied discount
/// is not itself subject to the Discount Authority Matrix in SalesCommands.cs,
/// since it's system-determined, not a manual override. Flagging this as an
/// explicit design decision, not an assumption to revisit if wrong).
///
/// BusinessUnitId nullable per Session 0 — null = tenant-wide rule.
///
/// Invariants:
/// - All conditions must match for the rule to apply (AND semantics — no OR
///   groups in this phase; that would need a condition-group tree, deferred)
/// - DiscountPercent must be 0-100
/// - Higher Priority evaluates first; PricingEngine applies only the
///   FIRST matching active rule (rules do not stack) — again an explicit
///   decision, flag if stacking is actually wanted
/// </summary>
public sealed class PriceRule : AggregateRoot<PriceRuleId>
{
    private readonly List<PriceRuleCondition> _conditions = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid? BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public int Priority { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public IReadOnlyList<PriceRuleCondition> Conditions => _conditions.AsReadOnly();

    private PriceRule() : base(PriceRuleId.New()) { }

    public static PriceRule Create(
        TenantId tenantId,
        string name,
        decimal discountPercent,
        Guid? businessUnitId = null,
        int priority = 0)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("PriceRule name is required.");
        if (discountPercent is < 0 or > 100)
            throw new SalesDomainException("PriceRule DiscountPercent must be between 0 and 100.");
        if (businessUnitId is Guid buId && buId == Guid.Empty)
            throw new SalesDomainException(
                "BusinessUnitId, when provided, cannot be an empty Guid. Pass null for tenant-wide.");

        var rule = new PriceRule
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name.Trim(),
            IsActive = true,
            Priority = priority,
            DiscountPercent = discountPercent
        };

        rule.RaiseDomainEvent(new PriceRuleCreated(
            rule.Id.Value, tenantId.Value, businessUnitId, rule.Name, discountPercent, DateTimeOffset.UtcNow));

        return rule;
    }

    public PriceRuleCondition AddCondition(string fieldName, PriceRuleOperator @operator, string value)
    {
        var condition = PriceRuleCondition.Create(fieldName, @operator, value);
        _conditions.Add(condition);
        return condition;
    }

    public void RemoveCondition(PriceRuleConditionId conditionId)
    {
        var condition = _conditions.FirstOrDefault(c => c.Id == conditionId)
            ?? throw new SalesDomainException(
                $"PriceRuleCondition {conditionId.Value} was not found on rule {Id.Value}.");
        _conditions.Remove(condition);
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new PriceRuleDeactivated(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// True only if every condition matches (AND semantics) and there is at
    /// least one condition — a rule with zero conditions never auto-applies
    /// (fail-closed; prevents an empty rule from silently discounting
    /// everything).
    /// </summary>
    public bool MatchesAll(IReadOnlyDictionary<string, string> fields) =>
        _conditions.Count > 0 && _conditions.All(c => c.Matches(fields));
}