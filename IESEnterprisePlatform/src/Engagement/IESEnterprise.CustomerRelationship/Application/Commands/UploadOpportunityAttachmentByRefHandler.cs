using IESEnterprise.CustomerRelationship.Application.Commands;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

/// <summary>
/// P5-04 — placeholder handler registration target.
///
/// IMPLEMENTATION NOTE (local):
/// Prefer reusing the existing UploadOpportunityStageAttachmentHandler logic
/// (same domain invariants: stage must match current opportunity status, size/type checks).
/// Options:
///  1. Extract shared private method and call from both multipart and by-ref handlers, or
///  2. Map this command onto the existing command type if it already accepts byte[].
///
/// This file exists so the by-ref API compiles against a known IRequest&lt;Guid&gt;.
/// Replace the body with a real call into your CRM attachment aggregate.
/// </summary>
public sealed class UploadOpportunityAttachmentByRefHandler
    : IRequestHandler<IESEnterprise.Api.Endpoints.UploadOpportunityAttachmentByRefCommand, Guid>
{
    // Intentionally left as a compile bridge — DO NOT ship without wiring to domain.
    // The Api project should not own the handler; move the command record into
    // CustomerRelationship.Application if your layering forbids Api types here.
    public Task<Guid> Handle(
        IESEnterprise.Api.Endpoints.UploadOpportunityAttachmentByRefCommand request,
        CancellationToken cancellationToken)
        => throw new NotImplementedException(
            "P5-04: wire UploadOpportunityAttachmentByRefHandler to the existing " +
            "UploadOpportunityStageAttachment domain path (same stage-gate rules).");
}
