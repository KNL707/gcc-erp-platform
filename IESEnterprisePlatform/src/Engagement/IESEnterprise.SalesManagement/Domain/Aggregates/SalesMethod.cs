using IESEnterprise.Platform.SharedKernel;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public sealed class SalesStage : Entity<Guid>
{
    public string Name { get; private set; }
    public int Order { get; private set; }
    public decimal ProbabilityPercent { get; private set; }   // 0–100

    private SalesStage() : base(Guid.Empty) { Name = string.Empty; }

    internal SalesStage(Guid id, string name, int order, decimal probabilityPercent)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Stage name is required.", nameof(name));
        if (order < 1)
            throw new ArgumentException("Stage order must be positive.", nameof(order));
        if (probabilityPercent < 0 || probabilityPercent > 100)
            throw new ArgumentOutOfRangeException(nameof(probabilityPercent), "Probability must be between 0 and 100.");

        Name = name;
        Order = order;
        ProbabilityPercent = probabilityPercent;
    }
}

public sealed class SalesMethod : AggregateRoot<SalesMethodId>
{
    private readonly List<SalesStage> _stages = [];

    public string TenantId { get; private set; }       // tenant slug — partition key
    public string Name { get; private set; }
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<SalesStage> Stages => _stages.AsReadOnly();

    private SalesMethod() : base(new SalesMethodId(Guid.Empty)) { Name = string.Empty; TenantId = string.Empty; }

    public static SalesMethod Create(string tenantId, string name, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
            throw new ArgumentException("TenantId is required.", nameof(tenantId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("SalesMethod name is required.", nameof(name));

        var method = new SalesMethod
        {
            Id = SalesMethodId.New(),
            TenantId = tenantId,
            Name = name.Trim(),
            Description = description?.Trim(),
            IsActive = true
        };

        method.RaiseDomainEvent(new SalesMethodCreated(method.Id, method.Name));
        return method;
    }

    public void AddStage(string stageName, int order, decimal probabilityPercent)
    {
        if (_stages.Any(s => s.Order == order))
            throw new SalesDomainException($"A stage with order {order} already exists in this method.");

        var stage = new SalesStage(Guid.NewGuid(), stageName, order, probabilityPercent);
        _stages.Add(stage);
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new SalesMethodDeactivated(Id));
    }
}
