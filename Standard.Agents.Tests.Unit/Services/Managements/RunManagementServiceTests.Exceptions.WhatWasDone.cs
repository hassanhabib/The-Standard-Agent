// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Moq;
using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Coordinations.Agents.Exceptions;
using Standard.Agents.Models.Loggings;
using Standard.Agents.Models.Orchestrations.Agents;
using Standard.Agents.Models.Orchestrations.Agents.Exceptions;
using Standard.Agents.Models.Orchestrations.Effects;
using Xeptions;
using Xunit;

namespace Standard.Agents.Tests.Unit.Services.Managements;

public partial class RunManagementServiceTests
{
    // A fault after a change (SPEC.md §4.10, v1.22): Direction performed a Sensitive act on the
    // first turn, then Decision faulted on the second. The run ends as a stop that says what it
    // did, with the fault's category and code, logged as the fault it was.
    [Fact]
    public async Task ShouldEndAsAStopSayingWhatWasDoneOnRunIfADependencyErrorOccursAfterAChangeAsync()
    {
        // given
        string randomPrompt = CreateRandomString();
        var innerException = new Xeption("The brain answered 503 Service Unavailable.");

        var orchestrationException =
            new AgentOrchestrationDependencyException(
                message: "Agent orchestration dependency error occurred, contact support.",
                innerException: innerException);

        var expectedLoggedException =
            new AgentCoordinationDependencyException(
                message: "Agent coordination dependency error occurred, contact support.",
                innerException: innerException);

        string expectedResult =
            "The brain answered 503 Service Unavailable. What was done: write_file index.html.";

        var expectedFailure = new AgentFailure(
            AgentFailureCategory.Dependency, AgentFailureCodes.DependencyFailed, expectedResult);

        this.dataCoordinationServiceMock.Setup(service =>
            service.RecallAsync(It.IsAny<AgentContext>()))
                .ReturnsAsync((AgentContext context) => context);

        int thoughts = 0;

        this.decisionCoordinationServiceMock.Setup(service =>
            service.ThinkAsync(It.IsAny<AgentContext>()))
                .Returns((AgentContext context) =>
                    thoughts++ == 0
                        ? ValueTask.FromResult(context with { Status = AgentStatus.Working })
                        : ValueTask.FromException<AgentContext>(orchestrationException));

        this.directionCoordinationServiceMock.Setup(service =>
            service.ActAsync(It.IsAny<AgentContext>()))
                .Returns((AgentContext context) =>
                {
                    AgentRun.Current!.RecordPerformed(
                        new PerformedEffect("write_file", "index.html <html/>", "written")
                        {
                            Scope = "index.html",
                            RiskLevel = RiskLevel.Sensitive
                        });

                    return ValueTask.FromResult(
                        context with { Status = AgentStatus.Working, Result = "written" });
                });

        // when
        AgentOutcome actualOutcome =
            await this.agentCoordinationService.RunAsync(new PromptRequest { Prompt = randomPrompt });

        // then
        actualOutcome.Status.Should().Be(AgentStatus.Failed);
        actualOutcome.Result.Should().Be(expectedResult);
        actualOutcome.Failure.Should().Be(expectedFailure);

        this.loggingBrokerMock.Verify(broker =>
            broker.LogErrorAsync(It.Is(SameExceptionAs(expectedLoggedException))),
                Times.Once);
    }

    // The same fault, with nothing performed, surfaces as it always did: a run that changed
    // nothing has nothing to report, and the caller gets the exception the door always threw.
    [Fact]
    public async Task ShouldStillThrowOnRunIfADependencyErrorOccursBeforeAnyChangeAsync()
    {
        // given
        string randomPrompt = CreateRandomString();
        var innerException = new Xeption("The brain answered 503 Service Unavailable.");

        var orchestrationException =
            new AgentOrchestrationDependencyException(
                message: "Agent orchestration dependency error occurred, contact support.",
                innerException: innerException);

        this.dataCoordinationServiceMock.Setup(service =>
            service.RecallAsync(It.IsAny<AgentContext>()))
                .ReturnsAsync((AgentContext context) => context);

        this.decisionCoordinationServiceMock.Setup(service =>
            service.ThinkAsync(It.IsAny<AgentContext>()))
                .ThrowsAsync(orchestrationException);

        // when
        ValueTask<AgentOutcome> runTask =
            this.agentCoordinationService.RunAsync(new PromptRequest { Prompt = randomPrompt });

        // then
        await Assert.ThrowsAsync<AgentCoordinationDependencyException>(runTask.AsTask);
        this.directionCoordinationServiceMock.Verify(service => service.ActAsync(It.IsAny<AgentContext>()), Times.Never);
    }
}
