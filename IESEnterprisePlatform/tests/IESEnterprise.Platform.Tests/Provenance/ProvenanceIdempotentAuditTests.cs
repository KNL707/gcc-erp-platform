using System;
using IESEnterprise.Platform.SharedKernel.Provenance;
using Xunit;

namespace IESEnterprise.Platform.Tests.Provenance;

/// <summary>
/// Sprint 1 unit tests for provenance types and accessor.
/// Integration tests (mediator + AuditLogDbContext) remain Skip until test host is wired.
/// </summary>
public sealed class ProvenanceIdempotentAuditTests
{
    [Fact]
    public void WriteProvenance_ForChat_sets_expected_fields()
    {
        var id = Guid.NewGuid();
        var user = Guid.NewGuid();
        var p = WriteProvenance.ForChat(id, "crm_create_lead", user);

        Assert.Equal(ChangeOrigin.AiAgent, p.Origin);
        Assert.Equal(id, p.CorrelationId);
        Assert.Equal(AiWritePath.Chat, p.Path);
        Assert.Equal("crm_create_lead", p.Feature);
        Assert.Equal(user, p.RequestedByUserId);
        Assert.Null(p.ApprovedByUserId);
        Assert.True(p.IsAiOrSystemWithParent);
    }

    [Fact]
    public void Accessor_Touch_is_noop_when_Current_is_null()
    {
        var accessor = new WriteProvenanceAccessor();
        accessor.Touch("Lead", Guid.NewGuid(), "Create");
        Assert.Empty(accessor.Touched);
    }

    [Fact]
    public void Accessor_Touch_records_when_AiAgent()
    {
        var accessor = new WriteProvenanceAccessor();
        var leadId = Guid.NewGuid();
        accessor.Set(WriteProvenance.ForChat(Guid.NewGuid(), "crm_create_lead", Guid.NewGuid()));
        accessor.Touch("Lead", leadId, "Create");

        Assert.Single(accessor.Touched);
        Assert.Equal("Lead", accessor.Touched[0].EntityType);
        Assert.Equal(leadId, accessor.Touched[0].EntityId);
        Assert.Equal("Create", accessor.Touched[0].Action);
    }
}
