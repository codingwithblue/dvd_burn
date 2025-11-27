using Runner.Service.Process;
using Xunit;

namespace Runner.Tests;

public class ArgBuilderTests
{
    [Fact]
    public void BuildCommandLine_SimpleArgs_NoQuoting()
    {
        var result = ArgBuilder.BuildCommandLine("cmd.exe", new[] { "/c", "echo", "hello" });
        Assert.Equal("cmd.exe /c echo hello", result);
    }

    [Fact]
    public void BuildCommandLine_ArgsWithSpaces_Quoted()
    {
        var result = ArgBuilder.BuildCommandLine("cmd.exe", new[] { "/c", "echo hello world" });
        Assert.Equal("cmd.exe /c \"echo hello world\"", result);
    }

    [Fact]
    public void BuildCommandLine_ArgsWithQuotes_Escaped()
    {
        var result = ArgBuilder.BuildCommandLine("cmd.exe", new[] { "say", "hello \"world\"" });
        Assert.Contains("\\\"", result);
    }

    [Fact]
    public void BuildCommandLine_NoArgs_OnlyExe()
    {
        var result = ArgBuilder.BuildCommandLine("notepad.exe", Array.Empty<string>());
        Assert.Equal("notepad.exe", result);
    }
}
