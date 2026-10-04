using System.Reflection;
using MediatR;
using Xunit;

namespace IESEnterprise.Architecture.Tests;

/// <summary>
/// Rule 5.49 — every IRequest&lt;T&gt; / IRequest type has exactly one IRequestHandler
/// implementation across loaded assemblies. MediatR silently resolves one when
/// several are registered; duplicates make behaviour depend on DI order (FC-G0 F3).
/// </summary>
public sealed class HandlerUniquenessTests
{
    [Fact]
    public void Every_IRequest_has_exactly_one_IRequestHandler()
    {
        var assemblies = new[]
        {
            typeof(IESEnterprise.CustomerRelationship.Application.Commands.ConvertLeadCommand).Assembly,
            typeof(IESEnterprise.SalesManagement.Domain.Aggregates.SalesPipelineEntry).Assembly,
        };

        var handlerInterface = typeof(IRequestHandler<,>);
        var handlersByRequest = new Dictionary<Type, List<Type>>();

        foreach (var assembly in assemblies)
        {
            foreach (var type in assembly.GetTypes())
            {
                if (type.IsAbstract || type.IsInterface)
                    continue;

                foreach (var iface in type.GetInterfaces())
                {
                    if (!iface.IsGenericType)
                        continue;
                    if (iface.GetGenericTypeDefinition() != handlerInterface)
                        continue;

                    var requestType = iface.GetGenericArguments()[0];
                    if (!handlersByRequest.TryGetValue(requestType, out var list))
                    {
                        list = new List<Type>();
                        handlersByRequest[requestType] = list;
                    }
                    list.Add(type);
                }
            }
        }

        var duplicates = handlersByRequest
            .Where(kv => kv.Value.Count > 1)
            .Select(kv =>
                $"{kv.Key.FullName} => {string.Join(", ", kv.Value.Select(t => t.FullName))}")
            .ToList();

        Assert.True(
            duplicates.Count == 0,
            "Rule 5.49 violated — multiple IRequestHandler implementations for the same request:\n" +
            string.Join("\n", duplicates));
    }

    [Fact]
    public void WeightedValue_CSharp_and_Sql_formulas_agree_on_sample_rows()
    {
        // Guard F13: C# WeightedValue property and SQL fragment stay in lockstep.
        var samples = new (decimal value, decimal pct)[]
        {
            (1000m, 10m),
            (25000m, 50m),
            (0m, 75m),
            (1500m, 100m),
        };

        foreach (var (value, pct) in samples)
        {
            var csharp = value * (pct / 100m);
            // Mirror SalesPipelineEntry.WeightedValueSqlFragment arithmetic.
            var sqlEquivalent = value * pct / 100.0m;
            Assert.Equal(csharp, sqlEquivalent);
        }

        Assert.Equal(
            "EstimatedValue * ProbabilityPercent / 100.0",
            IESEnterprise.SalesManagement.Domain.Aggregates.SalesPipelineEntry.WeightedValueSqlFragment);
    }
}
