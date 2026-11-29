// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Moq;
using Standard.Agents.Models.Clients.Agents;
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
}
