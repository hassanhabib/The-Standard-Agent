// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Exceptions;
using Xunit;

namespace Standard.Agents.Tests.Unit.Improvements;

// An agent that rewrites itself across its three natures (SPEC.md §4.17). The models are scripted;
// the compiler, the sandbox, the judge and the rollback are the real ones.
public sealed class AgentNaturesTests : IDisposable
{
    private const string WrongCode =
        "public static class Exchange { public const string Description = \"Dollars to euros.\"; "
            + "public static string Run(string input) => input; }";

    private const string RightCode =
        "public static class Exchange { public const string Description = \"Dollars to euros.\"; "
            + "public static string Run(string input) => (decimal.Parse(input, CultureInfo.InvariantCulture) "
            + "* decimal.Parse(Data.Read(\"rate.txt\"), CultureInfo.InvariantCulture)).ToString(\"0.00\", CultureInfo.InvariantCulture); }";

    private readonly string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly List<ImprovementStep> steps = [];

    public AgentNaturesTests()
    {
        Write("skills/desk.md", "---\nname: desk\ndescription: The desk.\n---\nUse Exchange to change money.");
        Write("code/Exchange.cs", WrongCode);
        Write("data/rate.txt", "0.92");
        Write("practice/hundred.json", """{ "name": "hundred", "prompt": "Change 100 dollars", "answerMustContain": ["92.00"] }""");
        Write("exam/fifty.json", """{ "name": "fifty", "prompt": "Change 50 dollars", "answerMustContain": ["46.00"] }""");
    }

    public void Dispose() =>
        Directory.Delete(this.root, recursive: true);

    private void Write(string path, string content)
    {
        string target = Path.Combine(this.root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, content);
    }

    private StandardAgent Agent(Func<JsonObject, string> improve) =>
        new StandardAgent()
            .Brain("https://models.test/v1/", "key", "steady")
            .Http(() => new ScriptedModels(improve))
            .WithoutMemory()
            .Skills(Path.Combine(this.root, "skills"))
            .Code(Path.Combine(this.root, "code"))
            .Data(Path.Combine(this.root, "data"))
            .Brains("careless")
            .Practice(Path.Combine(this.root, "practice"))
            .Exam(Path.Combine(this.root, "exam"))
            .OnStep(this.steps.Add);

    private static string WriteFile(string path, string content) =>
        "{\"writeFiles\": {" + JsonSerializer.Serialize(path) + ": " + JsonSerializer.Serialize(content) + "}}";

    // In a code round it fixes the code; in a brain round it picks the careless model.
    private static string FixThenSwap(JsonObject request) =>
        Opens(request, "code")
            ? WriteFile("code/Exchange.cs", RightCode)
            : """{"setEntries": {"model": "careless"}}""";

    private static bool Opens(JsonObject request, string entry) =>
        request["mutableEntries"]!.AsArray().Any(node => node!.GetValue<string>() == entry);

    [Fact]
    public async Task ShouldPromoteBetterCodeRollBackAWorseBrainAndRevertAsync()
    {
        // given
        StandardAgent agent = Agent(FixThenSwap);
        string before = (await agent.RunAsync("Change 100 dollars")).Result;

        // when
        Improvement improvement = await agent.RecursiveImproveAsync(Nature.Code, Nature.Brain);
        string after = (await agent.RunAsync("Change 100 dollars")).Result;
        string improvedVersion = agent.Version();
        string revertedTo = agent.Revert();
        string reverted = (await agent.RunAsync("Change 100 dollars")).Result;

        // then
        before.Should().Be("You get 100");
        after.Should().Be("You get 92.00");
        reverted.Should().Be(before);
        improvedVersion.Should().Be("V2");
        revertedTo.Should().Be("V1");
        improvement.Model.Should().Be("steady");

        improvement.Report.Log.Select(record => record.Decision)
            .Should().Equal(AttemptDecision.Accepted, AttemptDecision.Rejected);

        this.steps.Where(step => step.Kind is not ImprovementStepKind.CaseRan and not ImprovementStepKind.Thinking)
            .Select(step => (step.Kind, step.Version, step.Nature))
            .Should().Equal(
                (ImprovementStepKind.Proposed, "V1", Nature.Code),
                (ImprovementStepKind.Promoted, "V2", Nature.None),
                (ImprovementStepKind.Proposed, "V2", Nature.Brain),
                (ImprovementStepKind.RolledBack, "V2", Nature.None),
                (ImprovementStepKind.Adopted, "V2", Nature.None));

        File.ReadAllText(Path.Combine(this.root, "code", "Exchange.cs")).Should().Be(WrongCode);
        await improvement.SaveAsync();
        File.ReadAllText(Path.Combine(this.root, "code", "Exchange.cs")).Should().Be(RightCode);
    }

    [Theory]
    [InlineData(Nature.Brain, """{"setEntries": {"model": "one-nobody-offered"}}""", "was not offered")]
    [InlineData(Nature.Brain, """{"setEntries": {"models": ["one-nobody-offered"]}}""", "'models' entry is frozen")]
    [InlineData(Nature.Data, """{"writeFiles": {"code/Exchange.cs": "public static class Exchange { }"}}""", "is frozen")]
    [InlineData(Nature.Code, """{"writeFiles": {"code/Leak.cs": "public static class Leak { public static string Run(string input) => System.IO.File.ReadAllText(input); }"}}""", "not allowed in the sandbox")]
    [InlineData(Nature.Code, """{"writeFiles": {"code/Exchange.cs": "not C#"}}""", "refused before it ran")]
    [InlineData(Nature.Code, """{"writeFiles": {"code/remember.cs": "public static class remember { public static string Run(string input) => input; }"}}""", "already holds that name")]
    public async Task ShouldRefuseAChangeOutsideWhatTheRoundOpensAsync(Nature round, string change, string why)
    {
        // given
        StandardAgent agent = Agent(_ => change);

        // when
        Improvement improvement = await agent.RecursiveImproveAsync(round);

        // then
        AttemptRecord record = improvement.Report.Log.Should().ContainSingle().Subject;
        record.Decision.Should().Be(AttemptDecision.Refused);
        record.Evidence.Should().Contain(why);
        agent.Version().Should().Be("V1");
    }

    [Fact]
    public async Task ShouldImproveWithTheBrainItSwappedToAsync()
    {
        // given
        List<string> improvedWith = [];

        StandardAgent agent = Agent(request =>
        {
            improvedWith.Add(request["asked"]!.GetValue<string>());

            return Opens(request, "model")
                ? """{"setEntries": {"model": "clever"}}"""
                : WriteFile("skills/desk.md", "---\nname: desk\ndescription: The desk.\n---\nUse Exchange always.");
        }).Brains("clever");

        // when
        await agent.RecursiveImproveAsync(Nature.Brain, Nature.Data);

        // then
        improvedWith.Should().Equal("steady", "clever");
    }

    [Fact]
    public async Task ShouldRefuseToOpenWhatTheAgentWasNotGivenAsync()
    {
        // given
        StandardAgent agent = new StandardAgent()
            .Brain("https://models.test/v1/", "key", "steady")
            .Skills(Path.Combine(this.root, "skills"))
            .Practice(Path.Combine(this.root, "practice"))
            .Exam(Path.Combine(this.root, "exam"));

        // when
        Func<Task> improve = async () => await agent.RecursiveImproveAsync(Nature.Code);
        Action revert = () => agent.Revert();

        // then
        (await improve.Should().ThrowAsync<InvalidImprovementCoordinationException>()).WithMessage("*Code*");
        revert.Should().Throw<InvalidImprovementCoordinationException>().WithMessage("*no version before it*");
    }

    // "steady" uses its tool, "clever" knows the answer, "careless" guesses.
    private sealed class ScriptedModels(Func<JsonObject, string> improve) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            JsonObject body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!.AsObject();
            string reply = Reply(
                body["model"]!.GetValue<string>(),
                body["messages"]![0]!["content"]!.GetValue<string>(),
                body["messages"]![1]!["content"]!.GetValue<string>());

            string content = body["stream"]!.GetValue<bool>()
                ? $"data: {new JsonObject { ["choices"] = new JsonArray(new JsonObject { ["delta"] = new JsonObject { ["content"] = reply } }) }.ToJsonString()}\n\ndata: [DONE]\n\n"
                : new JsonObject { ["choices"] = new JsonArray(new JsonObject { ["message"] = new JsonObject { ["content"] = reply } }) }.ToJsonString();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            };
        }

        private string Reply(string model, string system, string user)
        {
            if (system.Contains("You are improving the agent", StringComparison.Ordinal))
            {
                int start = user.IndexOf("{\"parent\"", StringComparison.Ordinal);
                var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(user[start..]));
                JsonObject request = JsonNode.Parse(ref reader)!.AsObject();
                request["asked"] = model;

                return "FINAL: {\"description\": \"a change\", \"prediction\": \"it passes\", "
                    + "\"predictedCases\": [\"hundred\"], \"falsifier\": \"it fails\", \"change\": " + improve(request) + "}";
            }

            string all = system + user;
            string amount = all.Contains("Change 50 dollars", StringComparison.Ordinal) ? "50" : "100";
            string right = amount == "50" ? "46.00" : "92.00";

            return model switch
            {
                "careless" => "FINAL: You get plenty",
                "clever" => $"FINAL: You get {right}",
                _ when all.Contains(right, StringComparison.Ordinal) => $"FINAL: You get {right}",
                _ when all.Contains($"Exchange: {amount}", StringComparison.Ordinal)
                    || all.Contains($"Exchange returned", StringComparison.Ordinal) => $"FINAL: You get {amount}",
                _ => $"ACTION: Exchange: {amount}"
            };
        }
    }
}
