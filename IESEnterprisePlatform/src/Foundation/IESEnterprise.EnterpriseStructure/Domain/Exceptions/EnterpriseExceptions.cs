using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Domain.Exceptions;

public sealed class EnterpriseDomainException : Exception
{
    public EnterpriseDomainException(string message) : base(message) { }
}

public sealed class LegalEntityNotFoundException : Exception
{
    public LegalEntityNotFoundException(LegalEntityId id)
        : base($"LegalEntity '{id}' was not found.") { }
}

public sealed class BusinessUnitNotFoundException : Exception
{
    public BusinessUnitNotFoundException(BusinessUnitId id)
        : base($"BusinessUnit '{id}' was not found.") { }
}

public sealed class BusinessFunctionAlreadyEnabledException : Exception
{
    public BusinessFunctionAlreadyEnabledException(BusinessUnitId id, BusinessFunction function)
        : base($"BusinessFunction '{function}' is already enabled on BusinessUnit '{id}'.") { }
}

public sealed class LedgerRequiredForFunctionException : Exception
{
    public LedgerRequiredForFunctionException(BusinessUnitId id, BusinessFunction function)
        : base($"BusinessUnit '{id}' must be assigned a PrimaryLedger before enabling '{function}'.") { }
}

public sealed class EnterpriseAlreadyInitialisedException : Exception
{
    public EnterpriseAlreadyInitialisedException()
        : base("An Enterprise already exists for this Tenant. Only one Enterprise per Tenant is permitted.") { }
}
