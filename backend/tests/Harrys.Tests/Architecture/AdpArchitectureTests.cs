using Harrys.Api.Data;
using NetArchTest.Rules;
using Xunit;

namespace Harrys.Tests.Architecture;

public sealed class AdpArchitectureTests
{
    private static readonly System.Reflection.Assembly ApiAssembly = typeof(HarrysDbContext).Assembly;

    private static readonly string[] BaseNamespaces =
    [
        "Harrys.Api.Modules.Auditoria",
        "Harrys.Api.Modules.Configuracion",
        "Harrys.Api.Modules.Notifications",
        "Harrys.Api.Modules.Auth",
    ];

    private static readonly string[] DomainNamespaces =
    [
        "Harrys.Api.Modules.Inventory",
        "Harrys.Api.Modules.Schedule",
        "Harrys.Api.Modules.Strikes",
        "Harrys.Api.Modules.Fiado",
        "Harrys.Api.Modules.Loyalty",
        "Harrys.Api.Modules.Orders",
        "Harrys.Api.Modules.Reports",
    ];

    [Fact]
    public void CommonMustNotDependOnModulesOrCli()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespaceStartingWith("Harrys.Api.Common")
            .ShouldNot()
            .HaveDependencyOnAny("Harrys.Api.Modules", "Harrys.Api.Cli")
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailure(result));
    }

    [Fact]
    public void AllModuleNamespacesMustBeDeclaredInAdpMap()
    {
        var declared = BaseNamespaces.Concat(DomainNamespaces)
            .ToHashSet(StringComparer.Ordinal);

        const string prefix = "Harrys.Api.Modules.";
        var discovered = ApiAssembly.GetTypes()
            .Select(t => t.Namespace)
            .Where(ns => ns is not null && ns.StartsWith(prefix, StringComparison.Ordinal))
            .Select(ns =>
            {
                var rest = ns![prefix.Length..];
                var dot = rest.IndexOf('.', StringComparison.Ordinal);
                return prefix + (dot > 0 ? rest[..dot] : rest);
            })
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var undeclared = discovered.Where(ns => !declared.Contains(ns)).ToList();
        Assert.True(undeclared.Count == 0, $"Undeclared module namespace(s) in ADP map: {string.Join(", ", undeclared)}");
    }

    [Theory]
    [InlineData("Harrys.Api.Modules.Auth")]
    [InlineData("Harrys.Api.Modules.Configuracion")]
    [InlineData("Harrys.Api.Modules.Auditoria")]
    [InlineData("Harrys.Api.Modules.Notifications")]
    public void BaseModulesMustNotDependOnDomainModulesOrCli(string baseNamespace)
    {
        var forbidden = DomainNamespaces.Append("Harrys.Api.Cli").ToArray();
        var result = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespaceStartingWith(baseNamespace)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailure(result));
    }

    [Fact]
    public void BaseModulesRespectAcyclicOrder()
    {
        var auditoriaResult = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespaceStartingWith("Harrys.Api.Modules.Auditoria")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Harrys.Api.Modules.Configuracion",
                "Harrys.Api.Modules.Notifications",
                "Harrys.Api.Modules.Auth")
            .GetResult();
        Assert.True(auditoriaResult.IsSuccessful, FormatFailure(auditoriaResult));

        var configResult = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespaceStartingWith("Harrys.Api.Modules.Configuracion")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Harrys.Api.Modules.Notifications",
                "Harrys.Api.Modules.Auth")
            .GetResult();
        Assert.True(configResult.IsSuccessful, FormatFailure(configResult));

        var notifResult = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespaceStartingWith("Harrys.Api.Modules.Notifications")
            .ShouldNot()
            .HaveDependencyOn("Harrys.Api.Modules.Auth")
            .GetResult();
        Assert.True(notifResult.IsSuccessful, FormatFailure(notifResult));
    }

    [Fact]
    public void DomainModulesMustNotDependOnCli()
    {
        foreach (var module in DomainNamespaces)
        {
            var result = Types.InAssembly(ApiAssembly)
                .That()
                .ResideInNamespaceStartingWith(module)
                .ShouldNot()
                .HaveDependencyOn("Harrys.Api.Cli")
                .GetResult();

            Assert.True(result.IsSuccessful, FormatFailure(result));
        }
    }

    [Fact]
    public void LeafDomainModulesMustNotDependOnPeersOrHigherModules()
    {
        string[] leafModules =
        [
            "Harrys.Api.Modules.Inventory",
            "Harrys.Api.Modules.Schedule",
            "Harrys.Api.Modules.Strikes",
            "Harrys.Api.Modules.Fiado",
        ];

        string[] higherModules =
        [
            "Harrys.Api.Modules.Loyalty",
            "Harrys.Api.Modules.Orders",
            "Harrys.Api.Modules.Reports",
        ];

        foreach (var module in leafModules)
        {
            var forbidden = leafModules
                .Where(m => !string.Equals(m, module, StringComparison.Ordinal))
                .Concat(higherModules)
                .ToArray();

            var result = Types.InAssembly(ApiAssembly)
                .That()
                .ResideInNamespaceStartingWith(module)
                .ShouldNot()
                .HaveDependencyOnAny(forbidden)
                .GetResult();

            Assert.True(result.IsSuccessful, FormatFailure(result));
        }
    }

    [Fact]
    public void LoyaltyOrdersAndReportsRespectAcyclicOrder()
    {
        var loyaltyResult = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespaceStartingWith("Harrys.Api.Modules.Loyalty")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Harrys.Api.Modules.Strikes",
                "Harrys.Api.Modules.Fiado",
                "Harrys.Api.Modules.Orders",
                "Harrys.Api.Modules.Reports")
            .GetResult();
        Assert.True(loyaltyResult.IsSuccessful, FormatFailure(loyaltyResult));

        var ordersResult = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespaceStartingWith("Harrys.Api.Modules.Orders")
            .ShouldNot()
            .HaveDependencyOn("Harrys.Api.Modules.Reports")
            .GetResult();
        Assert.True(ordersResult.IsSuccessful, FormatFailure(ordersResult));

        var nonReportModules = DomainNamespaces
            .Where(ns => !string.Equals(ns, "Harrys.Api.Modules.Reports", StringComparison.Ordinal))
            .Concat(BaseNamespaces);

        foreach (var module in nonReportModules)
        {
            var result = Types.InAssembly(ApiAssembly)
                .That()
                .ResideInNamespaceStartingWith(module)
                .ShouldNot()
                .HaveDependencyOn("Harrys.Api.Modules.Reports")
                .GetResult();
            Assert.True(result.IsSuccessful, FormatFailure(result));
        }
    }

    private static string FormatFailure(NetArchTest.Rules.TestResult result)
    {
        if (result.IsSuccessful)
        {
            return string.Empty;
        }

        var failing = result.FailingTypeNames is { Count: > 0 }
            ? string.Join(", ", result.FailingTypeNames)
            : "(no failing type names)";
        return $"ADP violation detected in: {failing}";
    }
}
