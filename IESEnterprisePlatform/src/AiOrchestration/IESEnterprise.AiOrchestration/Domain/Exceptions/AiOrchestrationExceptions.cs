using System;
using System.Collections.Generic;
using System.Text;

namespace IESEnterprise.AiOrchestration.Domain.Exceptions;

public sealed class AiOrchestrationDomainException(string message) : Exception(message);
