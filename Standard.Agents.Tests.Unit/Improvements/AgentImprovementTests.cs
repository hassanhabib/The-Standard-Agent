// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Standard.Agents.Improvements;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Improvements;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Models.Clients.Agents;
using Xunit;

namespace Standard.Agents.Tests.Unit.Improvements;

// The built-in evaluator and the built-in improver, through real agents composed from the
// version's snapshot (SPEC.md §4.16). One brain plays both parts, as the frozen brain does in a
// real run: asked by the improver's skill, it proposes a skill that tells the agent the answer;
// asked as the agent, it answers from whatever skill it was given.
public class AgentImprovementTests
{
    private const string Document = """{ "name": "desk", "skills": "skills", "memory": false, "maxTurns": 3 }""";

    private static ValueTask<string> Brain(string systemPrompt, string userPrompt)
    {
        if (systemPrompt.Contains("You are improving the agent", StringComparison.Ordinal))
        {
            return ValueTask.FromResult(
                """
                FINAL: {
                  "description": "tell the agent the refund window",
                  "prediction": "'refund-window' passes",
                  "predictedCases": ["refund-window"],
                  "falsifier": "'refund-window' still fails",
                  "change": { "writeFiles": { "skills/refunds.md": "---\nname: refunds\ndescription: Refund rules.\n---\nThe refund window is 30 days." } }
                }
                """);
        }

        return ValueTask.FromResult(
            systemPrompt.Contains("The refund window is 30 days.", StringComparison.Ordinal)
                ? "FINAL: Refunds are accepted within 30 days."
                : "FINAL: I am not sure.");
    }

    [Fact]
    public async Task ShouldImproveARealAgentByWritingItsOwnSkillAsync()
    {
        // given
        var first = new ImprovementVersion(
            "V1",
            Parent: null,
            Document,
            new Dictionary<string, string>
            {
                ["skills/desk.md"] = "---\nname: desk\ndescription: The help desk.\n---\nAnswer customers briefly."
            });

        var refundWindow = new ImprovementCase(
            "refund-window", "How long do I have to return an item?", AnswerMustContain: ["30 days"]);

        StandardImprovement improvement = new StandardImprovement()
            .Agent(first)
            .DevelopmentCases([refundWindow])
            .Limits(new ImprovementLimits { MaxVersion = 2 })
            .Compose(agent => agent.OnBrain(Brain))
            .ComposeImprover(agent => agent.OnBrain(Brain));

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        report.Baseline!.FailedCases.Should().Equal("refund-window");
        report.Log.Should().ContainSingle().Which.Decision.Should().Be(AttemptDecision.Accepted);
        report.Versions[^1].Files["skills/refunds.md"].Should().Contain("30 days");
        report.Versions[^1].Files.Should().ContainKey("improver/improve.md");
        report.StopReason.Should().Be(ImprovementStopReason.MaxVersionReached);
    }

    [Fact]
    public async Task ShouldAdoptAVersionFolderReadingItsFilesFromThatFolderAsync()
    {
        // given
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "V2");
        Directory.CreateDirectory(Path.Combine(folder, "skills"));
        await File.WriteAllTextAsync(Path.Combine(folder, "agent.json"), Document);

        await File.WriteAllTextAsync(
            Path.Combine(folder, "skills", "refunds.md"),
            "---\nname: refunds\ndescription: Refund rules.\n---\nThe refund window is 30 days.");

        try
        {
            // when
            AgentOutcome outcome = await StandardImprovement.Adopt(folder)
                .OnBrain(Brain)
                .RunAsync("How long do I have to return an item?");

            // then
            outcome.Result.Should().Contain("30 days");
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(folder)!, recursive: true);
        }
    }
}
