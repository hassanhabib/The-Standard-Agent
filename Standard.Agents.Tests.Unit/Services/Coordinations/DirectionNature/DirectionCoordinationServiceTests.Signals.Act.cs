// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Moq;
using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Loggings;
using Standard.Agents.Models.Orchestrations.Agents;
using Xunit;

namespace Standard.Agents.Tests.Unit.Services.Coordinations.DirectionNature;

// Signals at the perimeter (SPEC.md §4.14.2): an act starting and returning, and an act that was
// not allowed to run and why, said at the moment Direction decides it.
public partial class DirectionCoordinationServiceTests
{
    private static List<AgentStreamEvent> SignalledOnThisRun()
    {
        List<AgentStreamEvent> signalled = [];

        AgentRun.Current!.SignalWriter = async streamEvent =>
        {
            lock (signalled)
            {
                signalled.Add(streamEvent);
            }
        };

        return signalled;
    }

    [Fact]
    public async Task ShouldSignalToolStartedThenToolCompletedAroundTheActOnActAsync()
    {
        // given
        AgentContext inputContext =
            CreateContextWithDirection("calculator", "1+1") with { ToolCallId = "call_7" };

        this.internalToolServiceMock.Setup(service =>
            service.HandlesAsync("calculator"))
                .ReturnsAsync(true);

        using IDisposable run = AgentRun.Begin();
        List<AgentStreamEvent> signalled = SignalledOnThisRun();
        int signalledBeforeTheAct = -1;

        this.internalToolServiceMock.Setup(service =>
            service.RunAsync("calculator", "1+1"))
                .ReturnsAsync(() =>
                {
                    signalledBeforeTheAct = signalled.Count;

                    return "2";
                });

        AgentSignal[] expectedSignals =
        [
            new AgentSignal(AgentSignalKind.ToolStarted, ["calculator"], CallId: "call_7"),
            new AgentSignal(AgentSignalKind.ToolCompleted, ["calculator"], CallId: "call_7")
        ];

        // when
        await this.directionCoordinationService.ActAsync(inputContext);

        // then
        signalled.Select(streamEvent => streamEvent.Signal)
            .Should().BeEquivalentTo(expectedSignals, options => options.WithStrictOrdering());

        signalled.Select(streamEvent => streamEvent.Content)
            .Should().Equal("tool started: calculator", "tool completed: calculator");

        signalledBeforeTheAct.Should().Be(1,
            because: "the start is said before the act runs, and the completion after it");
    }

    [Fact]
    public async Task ShouldNotSignalToolStartedForAReplayOnActAsync()
    {
        // given
        AgentContext inputContext = CreateContextWithDirection("calculator", "1+1");

        this.internalToolServiceMock.Setup(service =>
            service.HandlesAsync("calculator"))
                .ReturnsAsync(true);

        this.internalToolServiceMock.Setup(service =>
            service.RunAsync("calculator", "1+1"))
                .ReturnsAsync("2");

        using IDisposable run = AgentRun.Begin();
        List<AgentStreamEvent> signalled = SignalledOnThisRun();

        // when
        await this.directionCoordinationService.ActAsync(inputContext);
        await this.directionCoordinationService.ActAsync(inputContext);

        // then
        signalled.Count(streamEvent => streamEvent.Signal?.Kind == AgentSignalKind.ToolStarted)
            .Should().Be(1, because: "a run-once replay does not perform the act again");

        this.internalToolServiceMock.Verify(service =>
            service.RunAsync("calculator", "1+1"),
                Times.Once);
    }
}
