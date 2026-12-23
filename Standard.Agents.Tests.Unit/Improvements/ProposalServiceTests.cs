// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json;
using FluentAssertions;
using Moq;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Brokers.Proposals;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Foundations.Proposals;
using Xunit;
using static Standard.Agents.Tests.Unit.Improvements.Improvements;

namespace Standard.Agents.Tests.Unit.Improvements;

// A proposal is an experiment or it is nothing (SPEC.md §4.16): it says what it changes, what it
// predicts and what would disprove it, and it changes something.
public class ProposalServiceTests
{
    private readonly Mock<IProposalBroker> proposalBrokerMock = new();
    private readonly ProposalService proposalService;

    public ProposalServiceTests() =>
        this.proposalService = new ProposalService(this.proposalBrokerMock.Object, new Mock<ILoggingBroker>().Object);

    private static ProposalRequest Request()
    {
        ImprovementVersion version = Version();

        return new ProposalRequest(version, version, [], [], VersionSurface.MutableEntries);
    }

    private static readonly ProposalChange aChange =
        new(WriteFiles: new Dictionary<string, string> { ["skills/answer.md"] = "Changed." });

    public static TheoryData<Proposal> Unfalsifiable() =>
        new()
        {
            new Proposal("", "it passes 'total'", ["total"], "'total' still fails", aChange),
            new Proposal("rewrite the skill", "", ["total"], "'total' still fails", aChange),
            new Proposal("rewrite the skill", "it passes 'total'", ["total"], " ", aChange),
            new Proposal("rewrite the skill", "it passes 'total'", ["total"], "'total' still fails", new ProposalChange())
        };

    [Theory]
    [MemberData(nameof(Unfalsifiable))]
    public async Task ShouldRefuseAProposalThatIsNotAnExperimentAsync(Proposal proposal)
    {
        // given
        this.proposalBrokerMock
            .Setup(broker => broker.ProposeAsync(It.IsAny<ProposalRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(proposal);

        // when
        Func<Task> proposing = async () =>
            await this.proposalService.RetrieveProposalAsync(Request(), CancellationToken.None);

        // then
        (await proposing.Should().ThrowAsync<ProposalValidationException>())
            .WithInnerException<InvalidProposalException>();
    }

    [Fact]
    public async Task ShouldRefuseAnImproverReplyThatIsNotAProposalAsync()
    {
        // given
        this.proposalBrokerMock
            .Setup(broker => broker.ProposeAsync(It.IsAny<ProposalRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new JsonException("no JSON object"));

        // when
        Func<Task> proposing = async () =>
            await this.proposalService.RetrieveProposalAsync(Request(), CancellationToken.None);

        // then
        (await proposing.Should().ThrowAsync<ProposalValidationException>())
            .WithInnerException<InvalidProposalException>()
            .WithMessage("The improver did not answer with a proposal*");
    }
}
