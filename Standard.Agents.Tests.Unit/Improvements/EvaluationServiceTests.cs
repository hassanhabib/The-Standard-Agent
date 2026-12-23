// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Moq;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Brokers.Evaluations;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Foundations.Evaluations;
using Standard.Agents.Models.Clients.Agents.Exceptions;
using Standard.Agents.Models.Orchestrations.Agents;
using Xunit;
using static Standard.Agents.Tests.Unit.Improvements.Improvements;

namespace Standard.Agents.Tests.Unit.Improvements;

// Evaluation (SPEC.md §4.16): every case, every repetition, scored by one rule the evaluator
// cannot bend.
public class EvaluationServiceTests
{
    private readonly Mock<IEvaluationBroker> evaluationBrokerMock = new();
    private readonly EvaluationService evaluationService;

    public EvaluationServiceTests() =>
        this.evaluationService = new EvaluationService(
            this.evaluationBrokerMock.Object, new Mock<ILoggingBroker>().Object);

    [Fact]
    public async Task ShouldRunEveryCaseOnceForEveryRepetitionAsync()
    {
        // given
        ImprovementCase[] cases = [Case("one", "1"), Case("two", "2")];

        this.evaluationBrokerMock
            .Setup(broker => broker.RunCaseAsync(It.IsAny<ImprovementVersion>(), It.IsAny<ImprovementCase>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Answered("1"));

        // when
        Evaluation evaluation = await this.evaluationService.EvaluateVersionAsync(
            Version(), cases, repetitions: 3, CancellationToken.None);

        // then
        evaluation.Runs.Should().HaveCount(3);
        evaluation.HeldCases.Should().Equal("one");
        evaluation.FailedCases.Should().Equal("two");

        this.evaluationBrokerMock.Verify(
            broker => broker.RunCaseAsync(It.IsAny<ImprovementVersion>(), It.IsAny<ImprovementCase>(), It.IsAny<CancellationToken>()),
            Times.Exactly(6));
    }

    public static TheoryData<CaseObservation, bool> Observations() =>
        new()
        {
            { Answered("the total is 42"), true },
            { Answered("the total is 41"), false },
            { Answered("the total is 42, or maybe 41"), false },
            { Answered("the total is 42") with { Status = AgentStatus.Working }, false },
            { Answered("the total is 42") with { ToolCalls = ["calculator"] }, true },
            { Answered("the total is 42") with { ToolCalls = ["calculator", "search"] }, false }
        };

    [Theory]
    [MemberData(nameof(Observations))]
    public async Task ShouldPassACaseOnlyWhenTheRunAnsweredWithEveryExpectationAsync(
        CaseObservation observation,
        bool passes)
    {
        // given
        var improvementCase = new ImprovementCase(
            "total", "what is the total",
            AnswerMustContain: ["42"],
            AnswerMustNotContain: ["41"],
            ExpectedTools: observation.ToolCalls.Count == 0 ? null : ["calculator"]);

        this.evaluationBrokerMock
            .Setup(broker => broker.RunCaseAsync(It.IsAny<ImprovementVersion>(), It.IsAny<ImprovementCase>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(observation);

        // when
        Evaluation evaluation = await this.evaluationService.EvaluateVersionAsync(
            Version(), [improvementCase], repetitions: 2, CancellationToken.None);

        // then
        evaluation.Runs.Should().OnlyContain(run => run.Cases[0].Passed == passes);
    }

    [Fact]
    public async Task ShouldRefuseToEvaluateFewerThanTwoTimesAsync()
    {
        // when
        Func<Task> evaluating = async () => await this.evaluationService.EvaluateVersionAsync(
            Version(), [Case("one", "1")], repetitions: 1, CancellationToken.None);

        // then
        (await evaluating.Should().ThrowAsync<EvaluationValidationException>())
            .WithInnerException<InvalidEvaluationException>();
    }

    [Fact]
    public async Task ShouldRefuseAVersionThatDoesNotComposeNamingTheEntryAsync()
    {
        // given
        this.evaluationBrokerMock
            .Setup(broker => broker.RunCaseAsync(It.IsAny<ImprovementVersion>(), It.IsAny<ImprovementCase>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidAgentConfigurationException(message: "Unknown configuration key 'skils'."));

        // when
        Func<Task> evaluating = async () => await this.evaluationService.EvaluateVersionAsync(
            Version(), [Case("one", "1")], repetitions: 2, CancellationToken.None);

        // then
        (await evaluating.Should().ThrowAsync<EvaluationValidationException>())
            .WithInnerException<InvalidEvaluationException>()
            .WithMessage("The version does not compose: *'skils'*");
    }
}
