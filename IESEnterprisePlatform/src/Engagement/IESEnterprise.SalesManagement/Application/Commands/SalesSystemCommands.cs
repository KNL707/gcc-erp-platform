// FC-0: This file previously contained duplicate MediatR handlers for
// ConvertLeadCommand, CreateOpportunityCommand, and MarkOpportunityWonCommand
// (mirroring CRM handlers) plus SystemCreatePipelineEntryCommand /
// SystemMarkPipelineEntryWonCommand.
//
// Those handlers were deleted in FC-0 (Sales Forecasting plan).
// CRM handlers in CrmCommands.cs / CrmCommandsExtended.cs are the sole
// implementations. Pipeline entries are created/updated exclusively by
// MassTransit consumers (LeadConverted, OpportunityCreated, OpportunityWon,
// OpportunityLost, OpportunityStageAdvanced, OpportunityReassigned).
//
// Do not re-add command handlers for CRM commands here — rule 5.49
// (exactly one IRequestHandler per IRequest) is enforced by architecture tests.

namespace IESEnterprise.SalesManagement.Application.Commands;

// Intentionally empty after FC-0 cleanup.
