namespace Sitio.Application.Tests;

public class AssemblySmokeTests
{
    [Fact]
    public void Application_assembly_loads()
    {
        Assert.Equal("Sitio.Application", typeof(AssemblyMarker).Assembly.GetName().Name);
    }
}
