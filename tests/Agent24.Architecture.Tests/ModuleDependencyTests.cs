using System.Reflection;
using NetArchTest.Rules;

namespace Agent24.Architecture.Tests;

/// <summary>
/// Règles de dépendance de l'architecture (voir 01-architecture.md §5.3).
/// Un module ne référence jamais le Domain, l'Application ni l'Infrastructure d'un autre module :
/// seul le projet Contracts est partageable.
/// </summary>
public class ModuleDependencyTests
{
    private static readonly string[] Modules = ["Tenancy", "Channels", "Conversations", "Agent", "Catalog", "Orders", "Payments"];
    private static readonly string[] Layers = ["Contracts", "Domain", "Application", "Infrastructure"];

    public static IEnumerable<object[]> ModuleNames() => Modules.Select(m => new object[] { m });

    public static IEnumerable<object[]> ModuleLayers() =>
        Modules.SelectMany(m => Layers.Select(l => new object[] { m, l }));

    private static Assembly Load(string module, string layer) => Assembly.Load($"Agent24.{module}.{layer}");

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Domain_ne_depend_ni_de_Application_ni_de_Infrastructure(string module)
    {
        var result = Types.InAssembly(Load(module, "Domain"))
            .ShouldNot()
            .HaveDependencyOnAny($"Agent24.{module}.Application", $"Agent24.{module}.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Application_ne_depend_pas_de_Infrastructure(string module)
    {
        var result = Types.InAssembly(Load(module, "Application"))
            .ShouldNot()
            .HaveDependencyOn($"Agent24.{module}.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Application_ne_depend_pas_du_broker(string module)
    {
        var result = Types.InAssembly(Load(module, "Application"))
            .ShouldNot()
            .HaveDependencyOn("RabbitMQ.Client")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Contracts_ne_depend_pas_des_couches_internes_de_son_module(string module)
    {
        var result = Types.InAssembly(Load(module, "Contracts"))
            .ShouldNot()
            .HaveDependencyOnAny(
                $"Agent24.{module}.Domain",
                $"Agent24.{module}.Application",
                $"Agent24.{module}.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Domain_reste_pur_sans_framework_d_infrastructure(string module)
    {
        var result = Types.InAssembly(Load(module, "Domain"))
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "RabbitMQ.Client",
                "Npgsql",
                "StackExchange.Redis")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(ModuleLayers))]
    public void Un_module_ne_depend_pas_des_internes_d_un_autre_module(string module, string layer)
    {
        var forbidden = Modules
            .Where(other => other != module)
            .SelectMany(other => new[]
            {
                $"Agent24.{other}.Domain",
                $"Agent24.{other}.Application",
                $"Agent24.{other}.Infrastructure",
            })
            .ToArray();

        var result = Types.InAssembly(Load(module, layer))
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void SharedKernel_est_independant_de_l_infrastructure()
    {
        var result = Types.InAssembly(Agent24.SharedKernel.AssemblyReference.Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "RabbitMQ.Client",
                "Agent24.Application",
                "Agent24.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(TestResult result) =>
        result.IsSuccessful
            ? string.Empty
            : "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []);
}
