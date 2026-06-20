using System.Reflection;
using DeskFlow;

namespace DeskFlow.Tests;

public class VersionTests
{
    [Fact]
    public void AssemblyInformationalVersion_IsCurrentRelease()
    {
        var version = typeof(App).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        Assert.StartsWith("0.3.0", version);
    }
}
