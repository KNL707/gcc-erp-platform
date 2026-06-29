using System.Reflection;
using NetArchTest.Rules;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using Xunit;

namespace IESEnterprise.Architecture.Tests;

/// <summary>
/// Clean Architecture boundary enforcement tests.
/// Every test in this class corresponds to an ADR rule.
/// All tests run on every build and every pull request.
/// A failing test blocks deployment.
/// </summary>
public sealed class CleanArchitectureTests
{
    // ── Assembly references ────────────────────────────────────────────────
    // Add each bounded context assembly as it is created in subsequent sprints.
    private static readonly Assembly[] AllAssemblies =
    [
        typeof(IESEnterprise.Platform.SharedKernel.Domain.Primitives.IDomainEvent).Assembly,
        // Sprint 2:         typeof(IESEnterprise.Platform.Multitenancy.ITenantContext).Assembly,
        // Sprint 5: typeof(IESEnterprise.EnterpriseStructure.Domain.Aggregates.Enterprise).Assembly,
    ];

    // ── Namespace patterns ────────────────────────────────────────────────
    private const string DomainPattern = @".*\.Domain.*";
    private const string ApplicationPattern = @".*\.Application.*";
    private const string InfrastructurePattern = @".*\.Infrastructure.*";
    private const string PresentationPattern = @".*\.Presentation.*";

    // ── Forbidden infrastructure namespaces ───────────────────────────────
    private const string EfCoreNs      = "Microsoft.EntityFrameworkCore";
    private const string SqlServerNs   = "Microsoft.Data.SqlClient";
    private const string AspNetNs      = "Microsoft.AspNetCore";
    private const string MassTransitNs = "MassTransit";
    private const string BlazorNs      = "Microsoft.AspNetCore.Components";

    // ═════════════════════════════════════════════════════════════════════
    // DOMAIN LAYER RULES
    // ═════════════════════════════════════════════════════════════════════

    [Fact]
    public void Domain_must_not_reference_EfCore()
    {
        var result = Types.InAssemblies(AllAssemblies)
            .That().ResideInNamespaceMatching(DomainPattern)
            .ShouldNot().HaveDependencyOn(EfCoreNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            FormatFailure("Domain referenced EF Core", result));
    }

    [Fact]
    public void Domain_must_not_reference_SqlServer()
    {
        var result = Types.InAssemblies(AllAssemblies)
            .That().ResideInNamespaceMatching(DomainPattern)
            .ShouldNot().HaveDependencyOn(SqlServerNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            FormatFailure("Domain referenced SQL Server", result));
    }

    [Fact]
    public void Domain_must_not_reference_AspNetCore()
    {
        var result = Types.InAssemblies(AllAssemblies)
            .That().ResideInNamespaceMatching(DomainPattern)
            .ShouldNot().HaveDependencyOn(AspNetNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            FormatFailure("Domain referenced ASP.NET Core", result));
    }

    [Fact]
    public void Domain_must_not_reference_MassTransit()
    {
        var result = Types.InAssemblies(AllAssemblies)
            .That().ResideInNamespaceMatching(DomainPattern)
            .ShouldNot().HaveDependencyOn(MassTransitNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            FormatFailure("Domain referenced MassTransit", result));
    }

    // ═════════════════════════════════════════════════════════════════════
    // APPLICATION LAYER RULES
    // ═════════════════════════════════════════════════════════════════════

    [Fact]
    public void Application_must_not_reference_EfCore()
    {
        var result = Types.InAssemblies(AllAssemblies)
            .That().ResideInNamespaceMatching(ApplicationPattern)
            .ShouldNot().HaveDependencyOn(EfCoreNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            FormatFailure("Application referenced EF Core (Infrastructure leak)", result));
    }

    [Fact]
    public void Application_must_not_reference_SqlServer()
    {
        var result = Types.InAssemblies(AllAssemblies)
            .That().ResideInNamespaceMatching(ApplicationPattern)
            .ShouldNot().HaveDependencyOn(SqlServerNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            FormatFailure("Application referenced SQL Server directly", result));
    }

    [Fact]
    public void Application_must_not_reference_MassTransit()
    {
        var result = Types.InAssemblies(AllAssemblies)
            .That().ResideInNamespaceMatching(ApplicationPattern)
            .ShouldNot().HaveDependencyOn(MassTransitNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            FormatFailure("Application referenced MassTransit (Infrastructure leak)", result));
    }

    // ═════════════════════════════════════════════════════════════════════
    // PRESENTATION LAYER RULES
    // ═════════════════════════════════════════════════════════════════════

    [Fact]
    public void Presentation_must_not_reference_EfCore()
    {
        var result = Types.InAssemblies(AllAssemblies)
            .That().ResideInNamespaceMatching(PresentationPattern)
            .ShouldNot().HaveDependencyOn(EfCoreNs)
            .GetResult();

        Assert.True(result.IsSuccessful,
            FormatFailure("Presentation referenced EF Core (DbContext in Blazor component)", result));
    }

    // ═════════════════════════════════════════════════════════════════════
    // AGGREGATE RULES
    // ═════════════════════════════════════════════════════════════════════

    [Fact]
    public void All_aggregates_must_have_no_public_setters()
    {
        var aggregateRootType = typeof(AggregateRoot<>);

        var aggregates = AllAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.BaseType is { IsGenericType: true } &&
                        t.BaseType.GetGenericTypeDefinition() == aggregateRootType)
            .ToList();

        var violations = new List<string>();

        foreach (var aggregate in aggregates)
        {
            var publicSetters = aggregate
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.SetMethod is { IsPublic: true })
                .Select(p => $"{aggregate.Name}.{p.Name}")
                .ToList();

            violations.AddRange(publicSetters);
        }

        Assert.True(violations.Count == 0,
            $"Aggregate roots with public setters (invariant bypass risk):\n" +
            string.Join("\n", violations));
    }

    [Fact]
    public void All_domain_events_must_be_sealed_records()
    {
        var domainEventType = typeof(IDomainEvent);

        var violations = AllAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => domainEventType.IsAssignableFrom(t) &&
                        t != domainEventType &&
                        t.IsInterface == false)
            .Where(t => !t.IsSealed || !t.IsValueType && !IsRecord(t))
            .Select(t => t.FullName ?? t.Name)
            .ToList();

        Assert.True(violations.Count == 0,
            $"Domain events that are not sealed records:\n" +
            string.Join("\n", violations));
    }

    // ═════════════════════════════════════════════════════════════════════
    // COMMAND RULES — activated as commands are added in Sprint 5+
    // ═════════════════════════════════════════════════════════════════════

    [Fact]
    public void All_commands_must_have_PermissionAttribute()
    {
        var commandType = typeof(ICommand<>);
        var permissionAttr = typeof(PermissionAttribute);

        var violations = AllAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract &&
                        t.GetInterfaces().Any(i =>
                            i.IsGenericType &&
                            i.GetGenericTypeDefinition() == commandType))
            .Where(t => !t.GetCustomAttributes(permissionAttr, false).Any())
            .Select(t => t.FullName ?? t.Name)
            .ToList();

        Assert.True(violations.Count == 0,
            $"Commands missing [Permission] attribute (security gap):\n" +
            string.Join("\n", violations));
    }

    // ═════════════════════════════════════════════════════════════════════
    // HELPERS
    // ═════════════════════════════════════════════════════════════════════

    private static string FormatFailure(string description, TestResult result)
    {
        var failing = result.FailingTypeNames ?? [];
        return $"{description}:\n{string.Join("\n", failing)}";
    }

    private static bool IsRecord(Type t)
    {
        // Records have a compiler-generated EqualityContract property
        return t.GetProperty("EqualityContract",
            BindingFlags.Instance | BindingFlags.NonPublic) is not null;
    }
}
