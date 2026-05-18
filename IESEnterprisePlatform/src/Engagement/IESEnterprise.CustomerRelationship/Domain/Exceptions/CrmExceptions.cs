using IESEnterprise.CustomerRelationship.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Exceptions;

public sealed class CrmDomainException : Exception
{
    public CrmDomainException(string message) : base(message) { }
}

public sealed class AccountNotFoundException : Exception
{
    public AccountNotFoundException(AccountId id)
        : base($"Account '{id}' was not found.") { }
}

public sealed class ContactNotFoundException : Exception
{
    public ContactNotFoundException(ContactId id)
        : base($"Contact '{id}' was not found.") { }
}

public sealed class LeadNotFoundException : Exception
{
    public LeadNotFoundException(LeadId id)
        : base($"Lead '{id}' was not found.") { }
}

public sealed class LeadAlreadyQualifiedException : Exception
{
    public LeadAlreadyQualifiedException(LeadId id)
        : base($"Lead '{id}' has already been qualified and cannot be qualified again.") { }
}

public sealed class LeadAlreadyDisqualifiedException : Exception
{
    public LeadAlreadyDisqualifiedException(LeadId id)
        : base($"Lead '{id}' has already been disqualified.") { }
}

public sealed class OpportunityNotFoundException : Exception
{
public OpportunityNotFoundException(OpportunityId id)
    : base($"Opportunity '{id}' was not found.") { }
}
