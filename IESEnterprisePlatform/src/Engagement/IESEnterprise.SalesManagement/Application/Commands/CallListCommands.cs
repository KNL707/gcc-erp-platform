using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

[Permission("CallList:Create")]
public sealed record CreateCallListCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    Guid CreatedByUserId) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateCallListHandler(ICallListRepository repository)
    : IRequestHandler<CreateCallListCommand, Guid>
{
    public async Task<Guid> Handle(CreateCallListCommand command, CancellationToken ct)
    {
        var list = CallList.Create(
            new TenantId(command.TenantId),
            command.BusinessUnitId,
            command.Name,
            command.CreatedByUserId);

        await repository.AddAsync(list, ct);
        return list.Id.Value;
    }
}

[Permission("CallList:Manage")]
public sealed record AddCallListParticipantCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CallListId,
    Guid RelatedEntityId,
    string RelatedEntityType,
    string? DisplayName = null,
    int SortOrder = 0) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddCallListParticipantHandler(ICallListRepository repository)
    : IRequestHandler<AddCallListParticipantCommand, Guid>
{
    public async Task<Guid> Handle(AddCallListParticipantCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var list = await repository.FindByIdAsync(new CallListId(command.CallListId), tenantId, ct)
            ?? throw new SalesDomainException($"Call list '{command.CallListId}' was not found.");

        if (!Enum.TryParse<CallListRelatedEntityType>(command.RelatedEntityType, ignoreCase: true, out var relatedType))
            throw new SalesDomainException(
                $"'{command.RelatedEntityType}' is not a valid call-list related entity type.");

        var participant = list.AddParticipant(
            command.RelatedEntityId, relatedType, command.DisplayName, command.SortOrder);

        await repository.UpdateAsync(list, ct);
        return participant.Id.Value;
    }
}

[Permission("CallList:Claim")]
public sealed record ClaimNextCallListParticipantCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CallListId,
    Guid AgentUserId,
    int LeaseDurationSeconds = 300) : ICommand<Guid?>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ClaimNextCallListParticipantHandler(ICallListRepository repository)
    : IRequestHandler<ClaimNextCallListParticipantCommand, Guid?>
{
    public Task<Guid?> Handle(ClaimNextCallListParticipantCommand command, CancellationToken ct)
    {
        var duration = TimeSpan.FromSeconds(Math.Clamp(command.LeaseDurationSeconds, 30, 3600));
        return repository.ClaimNextAvailableAsync(
            new CallListId(command.CallListId),
            new TenantId(command.TenantId),
            command.AgentUserId,
            duration,
            ct);
    }
}

[Permission("CallList:Claim")]
public sealed record CompleteCallListParticipantCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CallListId,
    Guid ParticipantId,
    Guid AgentUserId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CompleteCallListParticipantHandler(ICallListRepository repository)
    : IRequestHandler<CompleteCallListParticipantCommand, Unit>
{
    public async Task<Unit> Handle(CompleteCallListParticipantCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var list = await repository.FindByIdAsync(new CallListId(command.CallListId), tenantId, ct)
            ?? throw new SalesDomainException($"Call list '{command.CallListId}' was not found.");

        list.CompleteParticipant(new CallListParticipantId(command.ParticipantId), command.AgentUserId);
        await repository.UpdateAsync(list, ct);
        return Unit.Value;
    }
}
