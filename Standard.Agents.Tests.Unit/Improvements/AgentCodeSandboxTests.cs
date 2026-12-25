// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Standard.Agents.Improvements.Brokers.Codes;
using Standard.Agents.Improvements.Brokers.Sandboxes;
using Standard.Agents.Improvements.Models.Codes;
using Xunit;

namespace Standard.Agents.Tests.Unit.Improvements;

// The agent's own code (SPEC.md §4.17) is compiled, held to what it may touch, and run in a
// process of its own. These run the real compiler and the real sandbox.
public class AgentCodeSandboxTests
{
    private static readonly Dictionary<string, string> noData = [];

    private static ValueTask<CompiledCode> CompileAsync(string source) =>
        new RoslynCodeBroker().CompileAsync(
            new Dictionary<string, string> { ["code/Tool.cs"] = source }, CancellationToken.None);

    private static string Tool(string body) =>
        "public static class Tool { public const string Description = \"A tool.\"; "
            + "public static string Run(string input) { " + body + " } }";

    [Fact]
    public async Task ShouldRunTheAgentsOwnCodeOnItsOwnDataAsync()
    {
        // given
        CompiledCode code = await CompileAsync(Tool(
            "decimal rate = decimal.Parse(Data.Read(\"rate.txt\"), CultureInfo.InvariantCulture); "
                + "return (decimal.Parse(input, CultureInfo.InvariantCulture) * rate).ToString(\"0.00\", CultureInfo.InvariantCulture);"));

        // when
        SandboxResult result = await new ProcessSandboxBroker().RunAsync(
            code, "Tool", "100", new Dictionary<string, string> { ["rate.txt"] = "0.92" }, CancellationToken.None);

        // then
        code.Problems.Should().BeEmpty();
        code.Tools.Should().ContainSingle().Which.Should().Be(new CodeTool("Tool", "A tool."));
        result.Should().Be(new SandboxResult(true, "92.00"));
    }

    [Theory]
    [InlineData("return System.IO.File.ReadAllText(input);")]
    [InlineData("return new System.Net.Http.HttpClient().GetStringAsync(input).Result;")]
    [InlineData("return System.Environment.GetEnvironmentVariable(\"PEERLLM_API_KEY\");")]
    [InlineData("return System.Diagnostics.Process.Start(input).ToString();")]
    [InlineData("return typeof(string).Assembly.Location;")]
    [InlineData("return input.GetType().Assembly.Location;")]
    [InlineData("return new Exception().TargetSite.Module.Name;")]
    [InlineData("Func<string, string> f = x => x; return f.Method.Module.Name;")]
    [InlineData("var name = Activator.CreateInstance(null, input); return \"\";")]
    [InlineData("System.Threading.Thread.Sleep(1); return \"\";")]
    [InlineData("Console.WriteLine(input); return \"\";")]
    [InlineData("AppContext.SetSwitch(input, true); return \"\";")]
    public async Task ShouldRefuseCodeThatReachesOutsideTheSandboxAsync(string body)
    {
        // when
        CompiledCode code = await CompileAsync(Tool(body));

        // then
        code.Problems.Should().NotBeEmpty();
        code.Image.Should().BeEmpty();
    }

    [Fact]
    public async Task ShouldRefuseNativeCodeAndAliasesAsync()
    {
        // when
        CompiledCode native = await CompileAsync(
            "public static class Tool { [System.Runtime.InteropServices.DllImport(\"libc\")] static extern int getpid(); "
                + "public static string Run(string input) => getpid().ToString(); }");

        CompiledCode aliased = await CompileAsync(
            "using F = System.IO.File; public static class Tool { public static string Run(string input) => F.ReadAllText(input); }");

        CompiledCode used = await CompileAsync(
            "using static System.IO.File; public static class Tool { public static string Run(string input) => ReadAllText(input); }");

        // then
        native.Problems.Should().NotBeEmpty();
        aliased.Problems.Should().NotBeEmpty();
        used.Problems.Should().NotBeEmpty();
    }

    [Fact]
    public async Task ShouldSayWhereCodeDoesNotCompileAsync()
    {
        // when
        CompiledCode code = await CompileAsync(Tool("return 5;"));

        // then
        code.Problems.Should().ContainSingle().Which.Should().StartWith("code/Tool.cs(1): CS0029");
    }

    [Fact]
    public async Task ShouldStopCodeThatDoesNotEndAsync()
    {
        // given
        CompiledCode code = await CompileAsync(Tool("while (true) { }"));

        // when
        SandboxResult result = await new ProcessSandboxBroker(TimeSpan.FromSeconds(2)).RunAsync(
            code, "Tool", "", noData, CancellationToken.None);

        // then
        result.Succeeded.Should().BeFalse();
        result.Output.Should().Contain("was stopped");
    }

    [Fact]
    public async Task ShouldContainCodeThatFailsAsync()
    {
        // given
        CompiledCode throws = await CompileAsync(Tool("return decimal.Parse(input).ToString();"));
        CompiledCode devours = await CompileAsync(Tool("var all = new List<byte[]>(); while (true) { all.Add(new byte[10_000_000]); }"));

        // when
        SandboxResult thrown = await new ProcessSandboxBroker().RunAsync(throws, "Tool", "ten", noData, CancellationToken.None);
        SandboxResult devoured = await new ProcessSandboxBroker().RunAsync(devours, "Tool", "", noData, CancellationToken.None);

        // then
        thrown.Succeeded.Should().BeFalse();
        thrown.Output.Should().StartWith("FormatException");
        devoured.Succeeded.Should().BeFalse();
    }
}
