// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Moq;
using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Brokers.Generators;
using Standard.Agents.Models.Brokers.Generators.V1;
using Standard.Agents.Models.Foundations.Judges;
using Standard.Agents.Models.Loggings;
using Standard.Agents.Models.Orchestrations.Agents;
using Standard.Agents.Services.Coordinations.Decision;
using Xunit;

namespace Standard.Agents.Tests.Unit.Services.Coordinations.DecisionNature;

// Signals (SPEC.md §4.14.2): what each guardian ruled, carried on the stream as data beside the
// prose, so a consumer never parses a sentence to learn what the loop decided.
public partial class DecisionCoordinationServiceTests
{
    [Fact]
    public async Task ShouldSignalGateRefusedOnTheRefusalStatusOnThinkStreamAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();

        this.gateServiceMock.Setup(service =>
            service.ScreenAsync(It.IsAny<string>()))
                .ReturnsAsync("refuse");

        var expectedSignal = new AgentSignal(AgentSignalKind.GateRefused, []);

        // when
        IDecisionStream decisionStream =
            this.decisionCoordinationService.ThinkStreamAsync(inputContext);

        List<AgentStreamEvent> actualEvents = await DrainAsync(decisionStream);

        // then
        AgentStreamEvent refusal = actualEvents.Single(streamEvent =>
            streamEvent.Content == "gate refused the request");

        refusal.Type.Should().Be(AgentStreamEventType.Status);
        refusal.Signal.Should().BeEquivalentTo(expectedSignal);
    }

    [Fact]
    public async Task ShouldSignalGateAcceptedWhenTheGateLetsTheRequestInOnThinkStreamAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateStreamAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .Returns(ToAsyncStream("FINAL: 42"));

        var expectedSignal = new AgentSignal(AgentSignalKind.GateAccepted, []);

        // when
        IDecisionStream decisionStream =
            this.decisionCoordinationService.ThinkStreamAsync(inputContext);

        List<AgentStreamEvent> actualEvents = await DrainAsync(decisionStream);

        // then
        AgentStreamEvent acceptance = actualEvents.Single(streamEvent =>
            streamEvent.Content == "gate accepted the request");

        acceptance.Type.Should().Be(AgentStreamEventType.Status);
        acceptance.Signal.Should().BeEquivalentTo(expectedSignal);

        actualEvents.IndexOf(acceptance).Should().Be(0,
            "the gate rules before the Brain drafts anything");
    }

    [Fact]
    public async Task ShouldNotSignalGateAcceptedForAVerdictTheRunAlreadyHeldOnThinkStreamAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateStreamAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .Returns(ToAsyncStream("FINAL: 42"));

        // A later turn of the same run: the prompt was screened once already, and a request
        // screened once is accepted once (SPEC.md §4.10, §4.14.2).
        using IDisposable run = AgentRun.Begin();
        AgentRun.Current!.RememberVerdict(inputContext.Prompt, "allow");

        // when
        IDecisionStream decisionStream =
            this.decisionCoordinationService.ThinkStreamAsync(inputContext);

        List<AgentStreamEvent> actualEvents = await DrainAsync(decisionStream);

        // then
        actualEvents.Should().NotContain(streamEvent =>
            streamEvent.Signal != null
                && streamEvent.Signal.Kind == AgentSignalKind.GateAccepted);

        this.gateServiceMock.Verify(service =>
            service.ScreenAsync(It.IsAny<string>()),
                Times.Never);
    }

    [Fact]
    public async Task ShouldSignalJudgeAcceptedWhenTheJudgeApprovesTheDraftOnThinkStreamAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateStreamAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .Returns(ToAsyncStream("FINAL: 42"));

        var expectedSignal = new AgentSignal(AgentSignalKind.JudgeAccepted, []);

        // when
        IDecisionStream decisionStream =
            this.decisionCoordinationService.ThinkStreamAsync(inputContext);

        List<AgentStreamEvent> actualEvents = await DrainAsync(decisionStream);

        // then
        AgentStreamEvent approval = actualEvents.Single(streamEvent =>
            streamEvent.Content == "judge accepted the draft");

        approval.Type.Should().Be(AgentStreamEventType.Status);
        approval.Signal.Should().BeEquivalentTo(expectedSignal);

        actualEvents.IndexOf(approval).Should().Be(actualEvents.Count - 1,
            "the judge rules on the draft after the Brain has written it");
    }

    [Fact]
    public async Task ShouldSignalJudgeRejectedOnTheRevisionStatusOnThinkStreamAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.judgeServiceMock.Setup(service =>
            service.EvaluateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(new Judgement { Score = 0.1, Reason = "off topic" });

        this.brainServiceMock.Setup(service =>
            service.GenerateStreamAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .Returns(ToAsyncStream("FINAL: 42"));

        var expectedSignal = new AgentSignal(AgentSignalKind.JudgeRejected, []);

        // when
        IDecisionStream decisionStream =
            this.decisionCoordinationService.ThinkStreamAsync(inputContext);

        List<AgentStreamEvent> actualEvents = await DrainAsync(decisionStream);

        // then
        AgentStreamEvent rejection = actualEvents.Single(streamEvent =>
            streamEvent.Content == "judge rejected the draft; revising");

        rejection.Type.Should().Be(AgentStreamEventType.Status);
        rejection.Signal.Should().BeEquivalentTo(expectedSignal);
        decisionStream.Result.Status.Should().Be(AgentStatus.Revising);
    }

    [Fact]
    public async Task ShouldSignalJudgeAcceptedThenContractRejectedOnThinkStreamAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext() with
        {
            Inference = new ResolvedInference
            {
                ResponseSchemaJson =
                    """{"type":"object","required":["answer"]}"""
            }
        };

        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateStreamAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .Returns(ToAsyncStream("FINAL: not json"));

        this.brainServiceMock.Setup(service =>
            service.GenerateStreamAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<ResolvedInference>(),
                It.IsAny<CancellationToken>()))
                    .Returns(ToAsyncStream("FINAL: not json"));

        AgentSignal[] expectedSignals =
        [
            new AgentSignal(AgentSignalKind.GateAccepted, []),
            new AgentSignal(AgentSignalKind.JudgeAccepted, []),
            new AgentSignal(AgentSignalKind.ContractRejected, [])
        ];

        // when
        IDecisionStream decisionStream =
            this.decisionCoordinationService.ThinkStreamAsync(inputContext);

        List<AgentStreamEvent> actualEvents = await DrainAsync(decisionStream);

        // then
        actualEvents
            .Where(streamEvent => streamEvent.Signal is not null)
            .Select(streamEvent => streamEvent.Signal)
            .Should().BeEquivalentTo(expectedSignals, options => options.WithStrictOrdering());

        actualEvents.Single(streamEvent =>
            streamEvent.Signal?.Kind == AgentSignalKind.ContractRejected)
                .Content.Should().Be("contract rejected the draft; revising");

        decisionStream.Result.Status.Should().Be(AgentStatus.Revising);
    }

    [Fact]
    public async Task ShouldSignalNonDecisionWhenTheDraftWasCutOffOnThinkStreamAsync()
    {
        // given — the provider stopped the model before it chose; the streamed door owes the
        // same revision the batched door makes, and a consumer learns it as data (SPEC.md §6.2)
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service => service.SpeaksNatively)
            .Returns(true);

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(
                It.IsAny<AgentContext>(), It.IsAny<IReadOnlyList<ToolDefinition>>()))
                    .ReturnsAsync(new GenerationResult
                    {
                        Content = "Here is the start of a very long plan, first I would",
                        FinishReason = "length",
                        CompletionTokens = 8192
                    });

        var expectedSignal = new AgentSignal(AgentSignalKind.NonDecision, []);

        // when
        IDecisionStream decisionStream =
            this.decisionCoordinationService.ThinkStreamAsync(inputContext);

        List<AgentStreamEvent> actualEvents = await DrainAsync(decisionStream);

        // then
        AgentStreamEvent nonDecision = actualEvents.Single(streamEvent =>
            streamEvent.Content == "the draft was not a decision; revising");

        nonDecision.Type.Should().Be(AgentStreamEventType.Status);
        nonDecision.Signal.Should().BeEquivalentTo(expectedSignal);
        decisionStream.Result.Status.Should().Be(AgentStatus.Revising);

        this.judgeServiceMock.Verify(service =>
            service.EvaluateAsync(It.IsAny<string>(), It.IsAny<string>()),
                Times.Never);
    }

}
