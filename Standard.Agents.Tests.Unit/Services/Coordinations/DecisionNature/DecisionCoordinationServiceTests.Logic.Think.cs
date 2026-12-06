// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Moq;
using Standard.Agents.Models.Brokers.Generators.V1;
using Standard.Agents.Models.Orchestrations.Agents;
using Xunit;

namespace Standard.Agents.Tests.Unit.Services.Coordinations.DecisionNature;

public partial class DecisionCoordinationServiceTests
{
    [Fact]
    public async Task ShouldThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("FINAL: 42");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("ReturnResponse");
        actualContext.Payload.Should().Be("42");
        actualContext.RawReply.Should().Be("FINAL: 42");
    }

    [Fact]
    public async Task ShouldParseActionFromFirstLineOnlyOnThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("ACTION: calculator: 1+1\nFINAL: wrong");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("calculator");
        actualContext.Payload.Should().Be("1+1");

        actualContext.Payload.Should().NotContain("wrong");
    }

    [Fact]
    public async Task ShouldPreserveMultilineFinalOnThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("FINAL: line one\nline two");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("ReturnResponse");
        actualContext.Payload.Should().Be("line one\nline two");
    }

    [Fact]
    public async Task ShouldPreserveColonsInToolInputOnThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("ACTION: fetch: https://example.com:8080/a?b=1");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("fetch");
        actualContext.Payload.Should().Be("https://example.com:8080/a?b=1");
    }

    [Fact]
    public async Task ShouldSetIntentToToolNameOnThinkIfActionAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("ACTION: calculator: 1+1");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.Intent.Should().Be("calculator");
    }

    [Fact]
    public async Task ShouldSetIntentToRespondOnThinkIfFinalAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("FINAL: 42");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.Intent.Should().Be("Respond");
    }

    [Fact]
    public async Task ShouldTreatNonProtocolReplyAsAnswerOnThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("just an answer, no prefix");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("ReturnResponse");
        actualContext.Payload.Should().Be("just an answer, no prefix");
    }

    [Theory]
    [InlineData("ACTION:")]
    [InlineData("ACTION: ")]
    [InlineData("ACTION: : missing tool name")]
    public async Task ShouldTreatEmptyActionAsAnswerOnThinkAsync(string reply)
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(reply);

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("ReturnResponse");
        actualContext.Intent.Should().Be("Respond");
    }

    [Fact]
    public async Task ShouldPassObservationsToBrainOnThinkAsync()
    {
        // given
        string observation = CreateRandomString();

        AgentContext inputContext = new()
        {
            Prompt = CreateRandomString(),
            SystemPrompt = CreateRandomString(),
            Observations = [observation]
        };

        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("FINAL: done");

        // when
        await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        this.brainServiceMock.Verify(service =>
            service.GenerateAsync(
                inputContext.SystemPrompt,
                It.Is<string>(userMessage => userMessage.Contains(observation))),
                    Times.Once);
    }

    [Fact]
    public async Task ShouldRouteStructuredToolCallOnThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(
                    "TOOL: {\"tool\":\"calculator\",\"arguments\":{\"expression\":\"47*89\"}}");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("calculator");
        actualContext.Intent.Should().Be("calculator");
        actualContext.Payload.Should().Contain("47*89");
    }

    [Fact]
    public async Task ShouldTreatMalformedToolCallAsAnswerOnThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("TOOL: this is not valid json");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("ReturnResponse");
    }

    [Fact]
    public async Task ShouldPeelNarrationBeforeInterpretingOnThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("SAY: Checking the numbers...\nACTION: calculator: 2+2");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("calculator");
        actualContext.Payload.Should().Be("2+2");
        actualContext.Narration.Should().Be("Checking the numbers...");
    }

    // At most one SAY per turn (SPEC.md §6.0): only the FIRST leading line is narration. A
    // second one is not — it is part of the reply, exactly as a non-supporting implementation
    // would have read it.
    [Fact]
    public async Task ShouldPeelOnlyTheFirstSayLineOnThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("SAY: one\nSAY: two\nACTION: calculator: 2+2");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.Narration.Should().Be("one");
        actualContext.DirectionType.Should().Be("ReturnResponse");
        actualContext.Payload.Should().Contain("SAY: two");
    }

    [Fact]
    public async Task ShouldCarryTheFinishReasonOfANativeGenerationOnThinkAsync()
    {
        // given — the provider said why it stopped; the tier above can only act on it if it travels
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();
        SetupJudgeApproves();

        this.brainServiceMock.Setup(service => service.SpeaksNatively)
            .Returns(true);

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(
                It.IsAny<AgentContext>(), It.IsAny<IReadOnlyList<ToolDefinition>>()))
                    .ReturnsAsync(new GenerationResult
                    {
                        Content = "The quote is forty dollars.",
                        FinishReason = "stop"
                    });

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.FinishReason.Should().Be("stop");
        actualContext.Payload.Should().Be("The quote is forty dollars.");
    }

    [Fact]
    public async Task ShouldReviseInsteadOfAnsweringWhenANativeGenerationWasCutWithNoCallOnThinkAsync()
    {
        // given — the provider stopped the model at its output limit before it made a call or
        // finished an answer. Read as an answer, the model's own working reached the person as a
        // draft (34,585 chars of it, live). Words that never ended are not an answer.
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

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.Status.Should().Be(AgentStatus.Revising);
        actualContext.Observations.Should().ContainSingle(observation =>
            observation.Contains("cut off", StringComparison.OrdinalIgnoreCase)
                && observation.Contains("8192", StringComparison.Ordinal));
        actualContext.CompletionTokens.Should().Be(8192);

        this.judgeServiceMock.Verify(service =>
            service.EvaluateAsync(It.IsAny<string>(), It.IsAny<string>()),
                Times.Never);
    }

    [Fact]
    public async Task ShouldRefuseWhenTheProviderFilteredTheGenerationOnThinkAsync()
    {
        // given — the provider withheld the generation itself. That is a refusal, not an empty
        // answer and not a non-decision to retry: the difference is the only thing the caller can
        // act on, and the TypeScript implementation already reads it so (SPEC.md §6.2).
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service => service.SpeaksNatively)
            .Returns(true);

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(
                It.IsAny<AgentContext>(), It.IsAny<IReadOnlyList<ToolDefinition>>()))
                    .ReturnsAsync(new GenerationResult
                    {
                        Content = string.Empty,
                        FinishReason = "content_filter"
                    });

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("Refuse");
        actualContext.Intent.Should().Be("Refuse");
        actualContext.Payload.Should().Be("I'm not able to help with that.");
        actualContext.Status.Should().NotBe(AgentStatus.Revising);

        this.judgeServiceMock.Verify(service =>
            service.EvaluateAsync(It.IsAny<string>(), It.IsAny<string>()),
                Times.Never);
    }

    [Fact]
    public async Task ShouldKeepAToolCallThatArrivedWholeWhateverTheFinishReasonSaysOnThinkAsync()
    {
        // given — the provider says "length", and the call is complete: a call is a decision
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service => service.SpeaksNatively)
            .Returns(true);

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(
                It.IsAny<AgentContext>(), It.IsAny<IReadOnlyList<ToolDefinition>>()))
                    .ReturnsAsync(new GenerationResult
                    {
                        ToolCalls = [new ModelToolCall("call_1", "calculator", "{}")],
                        FinishReason = "length"
                    });

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("calculator");
        actualContext.Status.Should().NotBe(AgentStatus.Revising);
    }

    [Fact]
    public async Task ShouldCarryNativeNarrationOnThinkAsync()
    {
        // given
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service => service.SpeaksNatively)
            .Returns(true);

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(
                It.IsAny<AgentContext>(), It.IsAny<IReadOnlyList<ToolDefinition>>()))
                    .ReturnsAsync(new GenerationResult
                    {
                        Narration = "Let me check...",
                        ToolCalls = [new ModelToolCall("call_1", "calculator", "{}")]
                    });

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.DirectionType.Should().Be("calculator");
        actualContext.Narration.Should().Be("Let me check...");
    }

    [Fact]
    public async Task ShouldReviseInsteadOfAnsweringWhenTheDraftIsEmptyOnThinkAsync()
    {
        // given — the model stopped with no words and no call. Handed on, that became the run's
        // answer, and a framework refusing an empty payload downstream ended the turn as a fault.
        // An empty reply is never an answer: it is a non-decision, and the turn is a revision.
        AgentContext inputContext = CreateRandomAgentContext();
        SetupGateAllows();

        this.brainServiceMock.Setup(service =>
            service.GenerateAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync("FINAL:");

        // when
        AgentContext actualContext =
            await this.decisionCoordinationService.ThinkAsync(inputContext);

        // then
        actualContext.Status.Should().Be(AgentStatus.Revising);
        actualContext.Observations.Should().ContainSingle(observation =>
            observation.Contains("empty", StringComparison.OrdinalIgnoreCase));

        this.judgeServiceMock.Verify(service =>
            service.EvaluateAsync(It.IsAny<string>(), It.IsAny<string>()),
                Times.Never);
    }
}
