using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Exceptions;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.ActivityLog.Application;

// Shared by both ActivityCommands.cs and ActivityQueries.cs. RelatedEntityType
// crosses the API boundary as a string (matches every other enum-carrying
// command/query in this codebase — enums stay domain-internal, primitives
// cross boundaries) and is parsed here, once.
internal static class ActivityRelatedEntityTypeParser
{
    public static RelatedEntityType Parse(string relatedEntityType)
    {
        if (!Enum.TryParse<RelatedEntityType>(relatedEntityType, ignoreCase: true, out var parsed))
            throw new ActivityDomainException(
                $"'{relatedEntityType}' is not a valid related entity type. " +
                $"Use {string.Join(", ", Enum.GetNames<RelatedEntityType>())}.");
        return parsed;
    }
}
