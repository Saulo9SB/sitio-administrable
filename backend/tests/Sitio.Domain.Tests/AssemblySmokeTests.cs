namespace Sitio.Domain.Tests;

public class AssemblySmokeTests
{
    [Fact]
    public void Domain_assembly_loads()
    {
        Assert.Equal("Sitio.Domain", typeof(AssemblyMarker).Assembly.GetName().Name);
    }
}
