// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Standard.Agents.Brokers.Approvals;
using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Tools;
using Xunit;

namespace Standard.Agents.Tests.Unit.Acceptance;

// Signals, end to end (SPEC.md §4.14.2). The stream's status events were prose written for a
// person, so a consumer that is not one, a dashboard or a studio drawing the run, learned what
// the loop decided by parsing a sentence. A signal is the same moment as data, in a closed
// vocabulary, carried beside the prose and never instead of it.
public class SignalTests
{
    private sealed class ScriptedTool : ITool
    {
        private readonly string output;

        public ScriptedTool(string name, string output)
        {
            Name = name;
            this.output = output;
        }

        public string Name { get; }
        public string Description => "A scripted tool.";

        public int ExecutionCount { get; private set; }

        public ValueTask<string> ExecuteAsync(string input)
        {
            ExecutionCount++;

            return ValueTask.FromResult(this.output);
        }
    }

    private static StandardAgent AgentThatReplies(params string[] replies)
    {
        var scriptedReplies = new Queue<string>(replies);

        return new StandardAgent()
            .OnBrain(async (_, _) =>
                scriptedReplies.Count > 1 ? scriptedReplies.Dequeue() : scriptedReplies.Peek());
    }

    private static async ValueTask<List<AgentStreamEvent>> DrainAsync(
        StandardAgent agent, string prompt)
    {
        List<AgentStreamEvent> events = [];

        await foreach (AgentStreamEvent streamEvent in agent.StreamPromptAsync(prompt))
        {
            events.Add(streamEvent);
        }

        return events;
    }

    private static List<AgentSignal> SignalsOf(IEnumerable<AgentStreamEvent> events) =>
        [.. events
            .Where(streamEvent => streamEvent.Signal is not null)
            .Select(streamEvent => streamEvent.Signal!)];

    [Fact]
    public async Task ShouldSignalApprovalRequiredOnTheHeldStatusAsync()
    {
        // given
        var tool = new ScriptedTool("wire_transfer", "transfer complete");

        StandardAgent agent = AgentThatReplies("ACTION: wire_transfer: 10000")
            .Tool(tool)
            .RequireApproval("wire_transfer");

        var expectedSignal =
            new AgentSignal(AgentSignalKind.ApprovalRequired, ["wire_transfer"]);

        // when
        List<AgentStreamEvent> events = await DrainAsync(agent, "pay the invoice");

        // then
        AgentStreamEvent held = events.Single(streamEvent =>
            streamEvent.Content == "an act is waiting for approval; the run is held");

        held.Type.Should().Be(AgentStreamEventType.Status);
        held.Signal.Should().BeEquivalentTo(expectedSignal);
        tool.ExecutionCount.Should().Be(0);
    }

    [Fact]
    public async Task ShouldSignalBudgetExceededOnTheStopStatusAsync()
    {
        // given
        StandardAgent agent = AgentThatReplies("ACTION: calculator: 1+1")
            .Tool(new ScriptedTool("calculator", "2"))
            .MaxTurns(20)
            .Budget(maxTokens: 40);

        var expectedSignal = new AgentSignal(AgentSignalKind.BudgetExceeded, ["tokens"]);

        // when
        List<AgentStreamEvent> events = await DrainAsync(agent, "what is one plus one");

        // then
        AgentStreamEvent stopped = events.Single(streamEvent =>
            streamEvent.Content.Contains("token budget", StringComparison.Ordinal));

        stopped.Type.Should().Be(AgentStreamEventType.Status);
        stopped.Signal.Should().BeEquivalentTo(expectedSignal);
    }

    [Fact]
    public async Task ShouldSignalToolsOfferedBeforeTheGateRulesEachTurnAsync()
    {
        // given
        StandardAgent agent = AgentThatReplies("ACTION: calculator: 1+1", "FINAL: 2")
            .Tool(new ScriptedTool("calculator", "2"));

        var expectedSignal =
            new AgentSignal(AgentSignalKind.ToolsOffered, ["calculator", "remember"]);

        // when
        List<AgentStreamEvent> events = await DrainAsync(agent, "what is one plus one");

        // then
        List<AgentStreamEvent> offerings =
            [.. events.Where(streamEvent =>
                streamEvent.Signal?.Kind == AgentSignalKind.ToolsOffered)];

        offerings.Should().HaveCount(2, because: "the run took two turns and each offers tools");

        offerings.Should().AllSatisfy(offering =>
        {
            offering.Type.Should().Be(AgentStreamEventType.Status);
            offering.Content.Should().Be("tools offered: calculator, remember");
            offering.Signal.Should().BeEquivalentTo(expectedSignal);
        });

        int firstGate = events.FindIndex(streamEvent =>
            streamEvent.Signal?.Kind == AgentSignalKind.GateAccepted);

        events.IndexOf(offerings[0]).Should().BeLessThan(firstGate,
            because: "what a turn offers is settled before Decision runs");
    }

    [Fact]
    public async Task ShouldCarryWhatATurnRecalledOnTheStreamAsync()
    {
        // given
        string secretMemory = "the customer's pin is 4417";

        StandardAgent agent = AgentThatReplies("FINAL: noted")
            .OnMemory(
                recall: async () => [secretMemory],
                remember: async _ => { });

        var expectedSignal = new AgentSignal(AgentSignalKind.Recalled, ["memory"]);

        // when
        List<AgentStreamEvent> events = await DrainAsync(agent, "what do you remember?");

        // then
        AgentStreamEvent recalled = events.Single(streamEvent =>
            streamEvent.Content == "recalled memory");

        recalled.Type.Should().Be(AgentStreamEventType.Status);
        recalled.Signal.Should().BeEquivalentTo(expectedSignal);

        events.IndexOf(recalled).Should().BeLessThan(
            events.FindIndex(streamEvent =>
                streamEvent.Signal?.Kind == AgentSignalKind.ToolsOffered),
            because: "Data runs before the turn's offering is said");

        events.Should().NotContain(streamEvent => streamEvent.Content.Contains(secretMemory),
            because: "a signal names the kind of source, never what it said");
    }

    [Fact]
    public async Task ShouldSignalToolDeniedByPolicyAsync()
    {
        // given
        var transfer = new ScriptedTool("wire_transfer", "transfer complete");

        StandardAgent agent = AgentThatReplies("ACTION: wire_transfer: 10000", "FINAL: not allowed")
            .Tool(new ScriptedTool("calculator", "2"))
            .Tool(transfer)
            .AllowTools("calculator");

        var expectedSignal = new AgentSignal(
            AgentSignalKind.ToolDenied, ["wire_transfer"], Reason: "policy");

        // when
        List<AgentStreamEvent> events = await DrainAsync(agent, "pay the invoice");

        // then
        AgentStreamEvent denied = events.Single(streamEvent =>
            streamEvent.Signal?.Kind == AgentSignalKind.ToolDenied);

        denied.Type.Should().Be(AgentStreamEventType.Status);
        denied.Content.Should().Be("tool denied: wire_transfer (policy)");
        denied.Signal.Should().BeEquivalentTo(expectedSignal);
        transfer.ExecutionCount.Should().Be(0);

        events.Should().NotContain(streamEvent =>
            streamEvent.Signal != null && streamEvent.Signal.Kind == AgentSignalKind.ToolStarted);
    }

    [Fact]
    public async Task ShouldSignalToolDeniedBySelectionAsync()
    {
        // given
        var webSearch = new ScriptedTool("web_search", "results");

        StandardAgent agent = AgentThatReplies("ACTION: web_search: weather", "FINAL: 4")
            .Tool(webSearch)
            .Tool(new ScriptedTool("calculator", "4"))
            .OnSelectTools((task, described) =>
                new ValueTask<IReadOnlyList<string>>(new[] { "calculator" }))
            .EnforceSelection();

        var expectedSignal = new AgentSignal(
            AgentSignalKind.ToolDenied, ["web_search"], Reason: "selection");

        // when
        List<AgentStreamEvent> events = await DrainAsync(agent, "what is 2 + 2?");

        // then
        AgentStreamEvent denied = events.Single(streamEvent =>
            streamEvent.Signal?.Kind == AgentSignalKind.ToolDenied);

        denied.Content.Should().Be("tool denied: web_search (selection)");
        denied.Signal.Should().BeEquivalentTo(expectedSignal);
        webSearch.ExecutionCount.Should().Be(0);

        events.Where(streamEvent => streamEvent.Signal?.Kind == AgentSignalKind.ToolsOffered)
            .Should().AllSatisfy(offering =>
                offering.Signal!.Subjects.Should().Equal("calculator"));
    }

    [Fact]
    public async Task ShouldSignalToolDeniedAtThePerimeterWhenApprovalIsRefusedAsync()
    {
        // given
        var transfer = new ScriptedTool("wire_transfer", "transfer complete");

        StandardAgent agent = AgentThatReplies("ACTION: wire_transfer: 10000", "FINAL: declined")
            .Tool(transfer)
            .RequireApproval("wire_transfer")
            .OnApproval(effect => ValueTask.FromResult(ApprovalDecision.Denied));

        var expectedSignal = new AgentSignal(
            AgentSignalKind.ToolDenied, ["wire_transfer"], Reason: "perimeter");

        // when
        List<AgentStreamEvent> events = await DrainAsync(agent, "pay the invoice");

        // then
        AgentStreamEvent denied = events.Single(streamEvent =>
            streamEvent.Signal?.Kind == AgentSignalKind.ToolDenied);

        denied.Content.Should().Be("tool denied: wire_transfer (perimeter)");
        denied.Signal.Should().BeEquivalentTo(expectedSignal);
        transfer.ExecutionCount.Should().Be(0);
    }

    [Fact]
    public async Task ShouldSignalRedactedWithLabelsAndNeverTheValueAsync()
    {
        // given
        string secretEmail = "jane@acme.com";

        StandardAgent agent = AgentThatReplies("FINAL: I emailed {{EMAIL_0}} as requested.")
            .Redact();

        var expectedSignal = new AgentSignal(AgentSignalKind.Redacted, ["EMAIL"]);

        // when
        List<AgentStreamEvent> events =
            await DrainAsync(agent, $"please email {secretEmail} the report");

        // then
        AgentStreamEvent redacted = events.Single(streamEvent =>
            streamEvent.Signal?.Kind == AgentSignalKind.Redacted);

        redacted.Type.Should().Be(AgentStreamEventType.Status);
        redacted.Content.Should().Be("redacted: EMAIL");
        redacted.Signal.Should().BeEquivalentTo(expectedSignal);

        events.Where(streamEvent => streamEvent.Signal is not null)
            .Should().AllSatisfy(signalled =>
            {
                signalled.Content.Should().NotContain(secretEmail);
                signalled.Signal!.Subjects.Should().NotContain(subject =>
                    subject.Contains(secretEmail));
            });
    }
}
