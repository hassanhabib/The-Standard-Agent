// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Models.Clients.Agents;
using Xunit;

namespace Standard.Agents.Tests.Unit.Improvements;

// Self-improvement as part of the agent (SPEC.md §4.16): an agent composed in code, given
// practice and an exam, improves itself in place, and only after the exam. One brain plays both
// parts: asked by the improver's skill it proposes a skill; asked as the agent it answers from
// the skills it was given.
public sealed class AgentSelfImprovementTests : IDisposable
{
    private const string RefundSkill =
        "---\nname: refunds\ndescription: Refund rules.\n---\nThe refund window is 30 days.";

    private readonly string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public AgentSelfImprovementTests()
    {
        Directory.CreateDirectory(Path.Combine(this.root, "skills"));
        Directory.CreateDirectory(Path.Combine(this.root, "practice"));
        Directory.CreateDirectory(Path.Combine(this.root, "exam"));

        File.WriteAllText(
            Path.Combine(this.root, "skills", "desk.md"),
            "---\nname: desk\ndescription: The help desk.\n---\nAnswer customers briefly.");

        File.WriteAllText(
            Path.Combine(this.root, "practice", "refund-window.json"),
            """{ "name": "refund-window", "prompt": "How long do I have to return an item?", "answerMustContain": ["30 days"] }""");

        File.WriteAllText(
            Path.Combine(this.root, "exam", "refund-shoes.json"),
            """{ "name": "refund-shoes", "prompt": "Can I still return shoes I bought?", "answerMustContain": ["30 days"] }""");
    }

    public void Dispose() =>
        Directory.Delete(this.root, recursive: true);

    private static Func<string, string, ValueTask<string>> Brain(bool learns = true) =>
        (systemPrompt, userPrompt) =>
        {
            if (systemPrompt.Contains("You are improving the agent", StringComparison.Ordinal))
            {
                string skill = learns ? RefundSkill : "---\nname: refunds\ndescription: Refund rules.\n---\nBe polite.";

                return ValueTask.FromResult(
                    "FINAL: {\"description\": \"tell the agent the refund window\", \"prediction\": \"it passes\", "
                        + "\"predictedCases\": [\"refund-window\"], \"falsifier\": \"it still fails\", "
                        + "\"change\": { \"writeFiles\": { \"skills/refunds.md\": "
                        + System.Text.Json.JsonSerializer.Serialize(skill) + " } } }");
            }

            if (systemPrompt.Contains("The refund window is 30 days.", StringComparison.Ordinal))
            {
                return ValueTask.FromResult("FINAL: Refunds are accepted within 30 days.");
            }

            return ValueTask.FromResult(
                systemPrompt.Contains("Be polite.", StringComparison.Ordinal) && userPrompt.Contains("return an item", StringComparison.Ordinal)
                    ? "FINAL: Refunds are accepted within 30 days."
                    : systemPrompt.Contains("Answer customers briefly.", StringComparison.Ordinal)
                        ? "FINAL: The desk is not sure."
                        : "FINAL: I am not sure.");
        };

    private StandardAgent Agent(bool learns = true) =>
        new StandardAgent()
            .OnBrain(Brain(learns))
            .WithoutMemory()
            .Skills(Path.Combine(this.root, "skills"))
            .Practice(Path.Combine(this.root, "practice"))
            .Exam(Path.Combine(this.root, "exam"));

    [Fact]
    public async Task ShouldImproveItselfInPlaceOnlyAfterTheExamAsync()
    {
        // given
        StandardAgent agent = Agent();
        AgentOutcome before = await agent.RunAsync("How long do I have to return an item?");

        // when
        Improvement improvement = await agent.RecursiveImproveAsync(rounds: 1);
        AgentOutcome after = await agent.RunAsync("How long do I have to return an item?");

        // then
        before.Result.Should().Contain("not sure");
        improvement.Improved.Should().BeTrue();
        improvement.Version.Should().Be("V2");
        after.Result.Should().Contain("30 days");
        improvement.Summary.Should().Contain("Improved: V1 -> V2").And.Contain("Exam: 0 of 1 before, 1 of 1 after.");

        improvement.Answers.Should().ContainSingle(answer => answer.Case == "refund-shoes")
            .Which.Should().Match<ImprovementAnswer>(answer =>
                answer.Exam && answer.PassedBefore == false && answer.PassedAfter == true
                    && answer.After!.Contains("30 days"));

        File.Exists(Path.Combine(this.root, "skills", "refunds.md")).Should().BeFalse();
    }

    [Fact]
    public async Task ShouldWriteTheImprovedSkillsOnlyWhenSavedAsync()
    {
        // given
        StandardAgent agent = Agent();
        Improvement improvement = await agent.RecursiveImproveAsync(rounds: 1);

        // when
        bool saved = await improvement.SaveAsync();

        // then
        saved.Should().BeTrue();
        File.ReadAllText(Path.Combine(this.root, "skills", "refunds.md")).Should().Be(RefundSkill);
        File.Exists(Path.Combine(this.root, "skills", "desk.md")).Should().BeTrue();
    }

    [Fact]
    public async Task ShouldStayAsItWasWhenTheExamDoesNotImproveAsync()
    {
        // given
        StandardAgent agent = Agent(learns: false);

        // when
        Improvement improvement = await agent.RecursiveImproveAsync(rounds: 1);
        AgentOutcome after = await agent.RunAsync("Can I still return shoes I bought?");
        bool saved = await improvement.SaveAsync();

        // then
        improvement.Report.Versions.Should().HaveCount(2);
        improvement.Improved.Should().BeFalse();
        improvement.Version.Should().Be("V1");
        improvement.Summary.Should().StartWith("Not kept");
        after.Result.Should().Be("The desk is not sure.");
        saved.Should().BeFalse();
        File.Exists(Path.Combine(this.root, "skills", "refunds.md")).Should().BeFalse();
    }

    [Fact]
    public async Task ShouldSayWhatIsMissingBeforeItImprovesAsync()
    {
        // given
        StandardAgent withoutSkills = new StandardAgent().OnBrain(Brain()).Practice("p").Exam("e");
        StandardAgent withoutPractice = new StandardAgent().OnBrain(Brain()).Skills(Path.Combine(this.root, "skills"));

        StandardAgent withoutExam = new StandardAgent().OnBrain(Brain())
            .Skills(Path.Combine(this.root, "skills"))
            .Practice(Path.Combine(this.root, "practice"));

        // when
        Func<Task> noSkills = async () => await withoutSkills.RecursiveImproveAsync();
        Func<Task> noPractice = async () => await withoutPractice.RecursiveImproveAsync();
        Func<Task> noExam = async () => await withoutExam.RecursiveImproveAsync();

        // then
        (await noSkills.Should().ThrowAsync<InvalidImprovementCoordinationException>())
            .WithMessage("*no skills folder*");

        (await noPractice.Should().ThrowAsync<InvalidImprovementCoordinationException>())
            .WithMessage("*.Practice(*");

        (await noExam.Should().ThrowAsync<InvalidImprovementCoordinationException>())
            .WithMessage("*.Exam(*");
    }
}
