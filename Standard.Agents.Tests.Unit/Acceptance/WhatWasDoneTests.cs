// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Moq;
using Standard.Agents.Brokers.Knowledges;
using Standard.Agents.Brokers.Memorys;
using Standard.Agents.Brokers.Skills;
using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Coordinations.Agents.Exceptions;
using Standard.Agents.Models.Foundations.Skills;
using Standard.Agents.Models.Orchestrations.Agents;
using Standard.Agents.Models.Orchestrations.Effects;
using Standard.Agents.Tools;
using Xunit;

namespace Standard.Agents.Tests.Unit.Acceptance;

// What a run that stopped without an answer says about the work it already did (SPEC.md §4.10,
// v1.22). Watched live: a run wrote a page to disk, asked the Brain what to do next, and the Brain
// did not answer; the fault was raised, the caller got an error and an empty answer, and the page
// sat on disk with nobody told. The record was there the whole time: these pin that it is read.
public class WhatWasDoneTests
{
    private const string FaultSentence =
        "The brain answered 503 Service Unavailable. It is running but failed this request: "
            + "try again, or check the provider.";

    // A tool that changes something and says where: a write is Sensitive, and its scope is the
    // first word of its input, the way a file tool names the path it is about to touch.
    private sealed class WritingTool(string name, RiskLevel risk, bool reversible = false) : ITool
    {
        public string Name { get; } = name;

        public string Description => $"Performs {Name}.";

        public string Parameters => "{}";

        public RiskLevel Risk => risk;

        public int Calls { get; private set; }

        public string ScopeOf(string input) =>
            input.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

        public ValueTask<string> ExecuteAsync(string input)
        {
            Calls++;

            return ValueTask.FromResult($"{Name} done");
        }

        public ValueTask<string?> CompensateAsync(string input, string outcome) =>
            ValueTask.FromResult<string?>(reversible ? $"reversed {outcome}" : null);
    }

    private static StandardAgent AgentThatRuns(IEnumerable<ITool> tools, Func<int, string> replyForTurn)
    {
        var skillBroker = new Mock<ISkillBroker>();
        skillBroker.Setup(broker => broker.SelectSkillsAsync()).ReturnsAsync(new List<Skill>());

        var memoryBroker = new Mock<IMemoryBroker>();
        memoryBroker.Setup(broker => broker.SelectMemoriesAsync()).ReturnsAsync([]);

        var knowledgeBroker = new Mock<IKnowledgeBroker>();

        knowledgeBroker.Setup(broker => broker.SelectKnowledgeAsync(It.IsAny<string>()))
            .ReturnsAsync([]);

        int turn = 0;

        return new StandardAgent()
            .UseSkills(skillBroker.Object)
            .UseMemory(memoryBroker.Object)
            .UseKnowledge(knowledgeBroker.Object)
            .Tools(tools)
            .OnBrain(async (systemPrompt, userPrompt) => replyForTurn(turn++));
    }

    // The Brain answers once, then the provider fails every call after it: the shape of a run
    // whose model went away after the first act.
    private static string WriteThenFault(int turn) =>
        turn == 0
            ? "ACTION: write_file: index.html <html>hello</html>"
            : throw new HttpRequestException(
                "scripted provider failure",
                inner: null,
                statusCode: HttpStatusCode.ServiceUnavailable);

    [Fact]
    public async Task ShouldEndAsAStopThatSaysWhatWasDoneWhenTheBrainFaultsAfterAChangeAsync()
    {
        // given
        var tool = new WritingTool("write_file", RiskLevel.Sensitive);
        StandardAgent agent = AgentThatRuns([tool], WriteThenFault).MaxTurns(5);

        // when
        AgentOutcome outcome = await agent.RunAsync("make the page");

        // then — a stop, not a raised fault: the file exists and the caller is told so
        tool.Calls.Should().Be(1);
        outcome.Status.Should().Be(AgentStatus.Failed);
        outcome.Failure.Should().NotBeNull();
        outcome.Failure!.Code.Should().Be(AgentFailureCodes.DependencyFailed);
        outcome.Failure.Category.Should().Be(AgentFailureCategory.Dependency);
        outcome.Failure.Message.Should().Be(outcome.Result);
        outcome.Result.Should().StartWith(FaultSentence);
        outcome.Result.Should().EndWith("What was done: write_file index.html.");
    }

    [Fact]
    public async Task ShouldStillSurfaceAFaultThatFoundNothingPerformedAsync()
    {
        // given — the Brain fails before the run changed anything: nothing to report
        var tool = new WritingTool("write_file", RiskLevel.Sensitive);

        StandardAgent agent = AgentThatRuns([tool], turn =>
            throw new HttpRequestException(
                "scripted provider failure",
                inner: null,
                statusCode: HttpStatusCode.ServiceUnavailable));

        // when
        ValueTask<AgentOutcome> runTask = agent.RunAsync("make the page");

        // then — the categorized error, exactly as before
        await Assert.ThrowsAsync<AgentCoordinationDependencyException>(runTask.AsTask);
        tool.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ShouldSayWhatWasDoneWhenTurnsRunOutAfterAChangeAsync()
    {
        // given — the run writes, then keeps asking for the same write until its turns run out
        var tool = new WritingTool("write_file", RiskLevel.Sensitive);

        StandardAgent agent =
            AgentThatRuns([tool], turn => "ACTION: write_file: index.html <html>hello</html>")
                .MaxTurns(2);

        // when
        AgentOutcome outcome = await agent.RunAsync("make the page");

        // then — once, from the record: the second ask was a replay and performed nothing
        tool.Calls.Should().Be(1);
        outcome.Failure!.Code.Should().Be(AgentFailureCodes.TurnsExhausted);
        outcome.Failure.Message.Should().Be(outcome.Result);
        outcome.Result.Should().EndWith("What was done: write_file index.html.");
        outcome.Result.Should().NotContain("nothing was delivered");
    }

    [Fact]
    public async Task ShouldSayWhatWasDoneWhenTheBudgetRunsOutAfterAChangeAsync()
    {
        // given — one token is spent by the first turn, so the second boundary stops the run
        var tool = new WritingTool("write_file", RiskLevel.Sensitive);

        StandardAgent agent =
            AgentThatRuns([tool], turn => $"ACTION: write_file: page{turn}.html <html>hello</html>")
                .MaxTurns(10)
                .Budget(maxTokens: 1);

        // when
        AgentOutcome outcome = await agent.RunAsync("make the pages");

        // then
        outcome.Status.Should().Be(AgentStatus.Failed);
        outcome.Failure!.Code.Should().Be(AgentFailureCodes.BudgetExhausted);
        outcome.Failure.Message.Should().Be(outcome.Result);
        outcome.Result.Should().EndWith("What was done: write_file page0.html.");
    }

    [Fact]
    public async Task ShouldSayNothingMoreWhenTheRunChangedNothingAsync()
    {
        // given — a Safe tool is a look, not a change; the stop reads as it always did
        var tool = new WritingTool("read_file", RiskLevel.Safe);

        StandardAgent agent =
            AgentThatRuns([tool], turn => $"ACTION: read_file: page{turn}.html")
                .MaxTurns(2);

        // when
        AgentOutcome outcome = await agent.RunAsync("read the pages");

        // then
        outcome.Failure!.Code.Should().Be(AgentFailureCodes.TurnsExhausted);
        outcome.Result.Should().NotContain("What was done");
    }

    [Fact]
    public async Task ShouldListOnlyTheChangesThatStandAfterCompensationAsync()
    {
        // given — the booking can be reversed, the email cannot; the run stops after both
        var booking = new WritingTool("book_flight", RiskLevel.Sensitive, reversible: true);
        var email = new WritingTool("send_email", RiskLevel.Irreversible);

        StandardAgent agent = AgentThatRuns([booking, email], turn => turn switch
            {
                0 => "ACTION: book_flight: LHR-JFK tomorrow",
                _ => "ACTION: send_email: alice@example.com your ticket is confirmed"
            })
            .MaxTurns(2)
            .CompensateOnFailure();

        // when
        AgentOutcome outcome = await agent.RunAsync("book me a flight");

        // then — what was undone is said, and only what stands is listed
        outcome.Result.Should().Contain("Unwound 1 of 2 effects.");
        outcome.Result.Should().Contain("'send_email' could not be undone; the effect stands.");
        outcome.Result.Should().EndWith("What was done: send_email alice@example.com.");
        outcome.Result.Should().NotContain("book_flight LHR-JFK");
    }

    [Fact]
    public async Task ShouldNeverReportAnArgumentOrAnOutputInWhatWasDoneAsync()
    {
        // given — a tool that names no scope is reported by its name alone (SPEC.md §4.10)
        var tool = new Mock<ITool>();
        tool.SetupGet(t => t.Name).Returns("send_sms");
        tool.SetupGet(t => t.Description).Returns("Sends a text.");
        tool.SetupGet(t => t.Parameters).Returns("{}");
        tool.SetupGet(t => t.Risk).Returns(RiskLevel.Irreversible);
        tool.Setup(t => t.ScopeOf(It.IsAny<string>())).Returns(string.Empty);
        tool.Setup(t => t.ExecuteAsync(It.IsAny<string>())).ReturnsAsync("sent to 4111");

        StandardAgent agent =
            AgentThatRuns([tool.Object], turn => $"ACTION: send_sms: +1555{turn} the code is 4111")
                .MaxTurns(2);

        // when
        AgentOutcome outcome = await agent.RunAsync("text them");

        // then
        outcome.Result.Should().EndWith("What was done: send_sms; send_sms.");
        outcome.Result.Should().NotContain("4111");
        outcome.Result.Should().NotContain("+1555");
    }

    [Fact]
    public async Task ShouldCarryTheFailureOnTheStatusEventThatReportsTheStopAsync()
    {
        // given — the same stop, read off the stream (SPEC.md §3.6, §4.14)
        var tool = new WritingTool("write_file", RiskLevel.Sensitive);
        StandardAgent agent = AgentThatRuns([tool], WriteThenFault).MaxTurns(5);

        // when
        AgentRunStream runStream = agent.RunStreamAsync(new PromptRequest { Prompt = "make the page" });
        List<AgentStreamEvent> events = [];

        await foreach (AgentStreamEvent streamEvent in runStream)
        {
            events.Add(streamEvent);
        }

        // then — one Status event carries the failure, the one that says the run stopped
        List<AgentStreamEvent> stops = events.Where(streamEvent => streamEvent.Failure is not null).ToList();

        stops.Should().HaveCount(1);
        stops[0].Type.Should().Be(AgentStreamEventType.Status);
        stops[0].Failure.Should().Be(runStream.Outcome.Failure);
        stops[0].Content.Should().Be(runStream.Outcome.Result);
        events.Should().NotContain(streamEvent => streamEvent.Type == AgentStreamEventType.Response);
    }
}
