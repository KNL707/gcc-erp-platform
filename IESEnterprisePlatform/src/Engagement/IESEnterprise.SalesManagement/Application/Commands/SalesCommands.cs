using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.Services;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.EnterpriseStructure.Application.Queries;
using IESEnterprise.Platform.Multitenancy;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// RESTORE IN PROGRESS - if this is all you see, pull artifacts/SalesCommands_RESTORE.cs from the agent and replace this file locally.
// Full restore attempted; if truncated see docs.

#error "SalesCommands.cs was accidentally truncated by an automated push. Restore from git history: git show 53846dac:IESEnterprisePlatform/src/Engagement/IESEnterprise.SalesManagement/Application/Commands/SalesCommands.cs and delete the AddBundleToQuoteCommand/Handler block (it lives in AddBundleToQuoteCommand.cs)."
