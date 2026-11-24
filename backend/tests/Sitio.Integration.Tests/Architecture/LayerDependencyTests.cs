using System.Reflection;
using NetArchTest.Rules;

namespace Sitio.Integration.Tests.Architecture;

/// <summary>
/// Reglas de capas: Domain ← Application ← Infrastructure ← AdminApi.
/// Ninguna capa interna puede depender de una externa ni de frameworks de infraestructura.
/// </summary>
[Trait("Category", "Architecture")]
public class LayerDependencyTests
{
    private const string Domain = "Sitio.Domain";
    private const string Application = "Sitio.Application";
    private const string Infrastructure = "Sitio.Infrastructure";
    private const string AdminApi = "Sitio.AdminApi";

    private static readonly Assembly DomainAssembly = typeof(Sitio.Domain.AssemblyMarker).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Sitio.Application.AssemblyMarker).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(Sitio.Infrastructure.AssemblyMarker).Assembly;

    [Fact]
    public void Domain_does_not_depend_on_other_layers_or_frameworks()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(Application, Infrastructure, AdminApi,
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql")
            .GetResult();

        AssertSuccessful(result);
    }

    [Fact]
    public void Application_does_not_depend_on_infrastructure_or_api()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(Infrastructure, AdminApi, "Microsoft.AspNetCore", "Npgsql")
            .GetResult();

        AssertSuccessful(result);
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_api()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn(AdminApi)
            .GetResult();

        AssertSuccessful(result);
    }

    [Theory]
    [InlineData(Domain, new[] { Application, Infrastructure, AdminApi })]
    [InlineData(Application, new[] { Infrastructure, AdminApi })]
    [InlineData(Infrastructure, new[] { AdminApi })]
    public void Project_references_point_inwards_only(string project, string[] forbidden)
    {
        var assembly = Assembly.Load(project);
        var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet();

        foreach (var layer in forbidden)
        {
            Assert.DoesNotContain(layer, referenced);
        }
    }

    private static void AssertSuccessful(TestResult result)
    {
        var offenders = string.Join(", ", result.FailingTypeNames ?? []);
        Assert.True(result.IsSuccessful, $"Tipos que violan la regla de capas: {offenders}");
    }
}
