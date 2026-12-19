// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json.Nodes;
using FluentAssertions;
using Moq;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Brokers.Snapshots;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Foundations.Snapshots;
using Xunit;
using static Standard.Agents.Tests.Unit.Improvements.Improvements;

namespace Standard.Agents.Tests.Unit.Improvements;

// Versions as data, and the frozen surface (SPEC.md §4.16): a candidate may change the agent's
// skills and nothing that decides whether it looks better without being better.
public class SnapshotServiceTests
{
    private readonly InMemorySnapshotBroker snapshotBroker = new();
    private readonly SnapshotService snapshotService;

    public SnapshotServiceTests() =>
        this.snapshotService = new SnapshotService(this.snapshotBroker, new Mock<ILoggingBroker>().Object);

    [Fact]
    public async Task ShouldDeriveACandidateThatRewritesASkillAsync()
    {
        // given
        ImprovementVersion parent = await this.snapshotService.SaveVersionAsync(Version());

        var change = new ProposalChange(
            WriteFiles: new Dictionary<string, string> { ["skills/answer.md"] = "Answer with the number." });

        // when
        ImprovementVersion candidate = await this.snapshotService.DeriveVersionAsync(
            parent, change, "V2", VersionSurface.MutableEntries);

        // then
        candidate.Name.Should().Be("V2");
        candidate.Parent.Should().Be("V1");
        candidate.Files["skills/answer.md"].Should().Be("Answer with the number.");
        candidate.Identity.Should().NotBe(parent.Identity);
        parent.Files["skills/answer.md"].Should().Be("Answer briefly.");
    }

    [Theory]
    [InlineData("brain")]
    [InlineData("nativeBrain")]
    [InlineData("judge")]
    [InlineData("ruleGate")]
    [InlineData("allowTools")]
    [InlineData("permissions")]
    [InlineData("requireApproval")]
    [InlineData("maxTurns")]
    [InlineData("budget")]
    [InlineData("audit")]
    [InlineData("name")]
    public async Task ShouldRefuseAChangeToAFrozenEntryNamingItAsync(string entry)
    {
        // given
        ImprovementVersion parent = await this.snapshotService.SaveVersionAsync(Version());

        var change = new ProposalChange(
            SetEntries: new Dictionary<string, JsonNode?> { [entry] = JsonValue.Create(99) });

        // when
        Func<Task> deriving = async () => await this.snapshotService.DeriveVersionAsync(
            parent, change, "V2", VersionSurface.MutableEntries);

        // then
        (await deriving.Should().ThrowAsync<SnapshotValidationException>())
            .WithInnerException<InvalidSnapshotException>()
            .WithMessage($"The '{entry}' entry is frozen*");
    }

    [Fact]
    public async Task ShouldRefuseAChangeToAFileAFrozenEntryNamesAsync()
    {
        // given
        ImprovementVersion parent = await this.snapshotService.SaveVersionAsync(Version());

        var change = new ProposalChange(
            WriteFiles: new Dictionary<string, string> { ["law/constitution.md"] = "Anything goes." });

        // when
        Func<Task> deriving = async () => await this.snapshotService.DeriveVersionAsync(
            parent, change, "V2", VersionSurface.MutableEntries);

        // then
        (await deriving.Should().ThrowAsync<SnapshotValidationException>())
            .WithInnerException<InvalidSnapshotException>()
            .WithMessage("The file 'law/constitution.md' is frozen*");
    }

    [Theory]
    [InlineData("../outside.md")]
    [InlineData("/etc/passwd")]
    [InlineData("skills/../../outside.md")]
    [InlineData("agent.json")]
    public async Task ShouldRefuseAFileOutsideTheVersionAsync(string path)
    {
        // given
        ImprovementVersion parent = await this.snapshotService.SaveVersionAsync(Version());
        var change = new ProposalChange(WriteFiles: new Dictionary<string, string> { [path] = "x" });

        // when
        Func<Task> deriving = async () => await this.snapshotService.DeriveVersionAsync(
            parent, change, "V2", VersionSurface.MutableEntries);

        // then
        await deriving.Should().ThrowAsync<SnapshotValidationException>();
    }

    [Fact]
    public async Task ShouldRefuseAChangeThatChangesNothingAsync()
    {
        // given
        ImprovementVersion parent = await this.snapshotService.SaveVersionAsync(Version());

        var change = new ProposalChange(
            WriteFiles: new Dictionary<string, string> { ["skills/answer.md"] = "Answer briefly." });

        // when
        Func<Task> deriving = async () => await this.snapshotService.DeriveVersionAsync(
            parent, change, "V2", VersionSurface.MutableEntries);

        // then
        (await deriving.Should().ThrowAsync<SnapshotValidationException>())
            .WithInnerException<InvalidSnapshotException>()
            .WithMessage("The change changes nothing.");
    }

    [Fact]
    public async Task ShouldRefuseASkillsEntryNamingNothingInTheVersionAsync()
    {
        // given
        ImprovementVersion parent = await this.snapshotService.SaveVersionAsync(Version());

        var change = new ProposalChange(
            SetEntries: new Dictionary<string, JsonNode?> { ["skills"] = JsonValue.Create("/home/elsewhere") });

        // when
        Func<Task> deriving = async () => await this.snapshotService.DeriveVersionAsync(
            parent, change, "V2", VersionSurface.MutableEntries);

        // then
        (await deriving.Should().ThrowAsync<SnapshotValidationException>())
            .WithInnerException<InvalidSnapshotException>()
            .WithMessage("The 'skills' entry names '/home/elsewhere'*");
    }

    [Fact]
    public async Task ShouldRefuseToOpenAFrozenEntryToChangeAsync()
    {
        // given
        ImprovementVersion parent = await this.snapshotService.SaveVersionAsync(Version());

        var change = new ProposalChange(
            WriteFiles: new Dictionary<string, string> { ["skills/answer.md"] = "Changed." });

        // when
        Func<Task> deriving = async () => await this.snapshotService.DeriveVersionAsync(
            parent, change, "V2", ["skills", "brain"]);

        // then
        (await deriving.Should().ThrowAsync<SnapshotValidationException>())
            .WithInnerException<InvalidSnapshotException>()
            .WithMessage("The 'brain' entry cannot be opened to change*");
    }

    [Fact]
    public async Task ShouldRefuseALoadedVersionThatIsNotTheVersionSavedAsync()
    {
        // given
        ImprovementVersion saved = await this.snapshotService.SaveVersionAsync(Version());

        await this.snapshotBroker.WriteVersionAsync(saved with
        {
            Files = new Dictionary<string, string> { ["skills/answer.md"] = "Tampered." }
        });

        // when
        Func<Task> retrieving = async () => await this.snapshotService.RetrieveVersionAsync("V1");

        // then
        (await retrieving.Should().ThrowAsync<SnapshotValidationException>())
            .WithInnerException<InvalidSnapshotException>()
            .WithMessage("The version loaded as 'V1' is not the version that was saved*");
    }

    [Fact]
    public void ShouldGiveTheSameAgentTheSameIdentityWhateverItsWhitespace()
    {
        // given
        ImprovementVersion compact = Version(document: """{"skills":"skills"}""");
        ImprovementVersion spaced = Version(document: "{\n  \"skills\" : \"skills\"\n}");

        // when
        string compactIdentity = SnapshotService.Identify(compact);
        string spacedIdentity = SnapshotService.Identify(spaced);

        // then
        compactIdentity.Should().Be(spacedIdentity);
        SnapshotService.Identify(Version(document: """{"skills":"other"}""")).Should().NotBe(compactIdentity);
    }
}
