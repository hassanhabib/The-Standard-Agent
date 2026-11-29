// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Moq;
using Standard.Agents.Models.Brokers.Sessions;
using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Loggings;
using Standard.Agents.Models.Orchestrations.Agents;
using Xunit;

namespace Standard.Agents.Tests.Unit.Services.Coordinations.DataNature;

// Recalled (SPEC.md §4.14.2): which kinds of source contributed to the turn, once per kind, and
// never the content recalled.
public partial class DataCoordinationServiceTests
{
    [Fact]
    public async Task ShouldSignalEachKindOfSourceThatContributedOnRecallAsync()
    {
        // given
        string secretMemory = CreateRandomString();

        AgentContext inputContext = CreateRandomAgentContext() with
        {
            History = [new AgentTurn(CreateRandomString(), CreateRandomString())]
        };

        this.skillServiceMock.Setup(service =>
            service.RetrieveSkillsAsync())
                .ReturnsAsync(CreateRandomString());

        this.memoryServiceMock.Setup(service =>
            service.RecallMemoriesAsync())
                .ReturnsAsync([secretMemory]);

        this.knowledgeServiceMock.Setup(service =>
            service.RetrieveSourcedKnowledgeAsync(It.IsAny<string>()))
                .ReturnsAsync([CreateRandomKnowledgeResult(source: "guide.md")]);

        List<AgentStreamEvent> signalled = [];
        using IDisposable run = AgentRun.Begin();

        AgentRun.Current!.SignalWriter = async streamEvent => signalled.Add(streamEvent);

        AgentSignal[] expectedSignals =
        [
            new AgentSignal(AgentSignalKind.Recalled, ["skills"]),
            new AgentSignal(AgentSignalKind.Recalled, ["knowledge"]),
            new AgentSignal(AgentSignalKind.Recalled, ["memory"]),
            new AgentSignal(AgentSignalKind.Recalled, ["session"])
        ];

        // when
        await this.dataCoordinationService.RecallAsync(inputContext);

        // then
        signalled.Select(streamEvent => streamEvent.Signal)
            .Should().BeEquivalentTo(expectedSignals, options => options.WithStrictOrdering());

        signalled.Select(streamEvent => streamEvent.Content).Should().Equal(
            "recalled skills", "recalled knowledge", "recalled memory", "recalled session");

        signalled.Should().AllSatisfy(streamEvent =>
        {
            streamEvent.Type.Should().Be(AgentStreamEventType.Status);
            streamEvent.Content.Should().NotContain(secretMemory);
        });
    }
}
