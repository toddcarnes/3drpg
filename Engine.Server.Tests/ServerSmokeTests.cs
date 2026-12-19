namespace Engine.Server.Tests;

using System.Reflection;
using Xunit;

public sealed class ServerSmokeTests
{
    [Fact]
    public void EngineServerAssembly_IsLoadable()
    {
        var assembly = Assembly.Load("Engine.Server");

        Assert.NotNull(assembly);
        Assert.Contains(assembly.GetTypes(), t => t.FullName == "Engine.Server.Program");
    }

    [Fact]
    public void EngineServerAssembly_HasEntryPoint()
    {
        var assembly = Assembly.Load("Engine.Server");

        Assert.NotNull(assembly.EntryPoint);
        Assert.Equal("Main", assembly.EntryPoint!.Name);
    }

    [Fact]
    public void EngineProtocolAssembly_IsLoadable()
    {
        var assembly = Assembly.Load("Engine.Protocol");

        Assert.NotNull(assembly);
    }
}
