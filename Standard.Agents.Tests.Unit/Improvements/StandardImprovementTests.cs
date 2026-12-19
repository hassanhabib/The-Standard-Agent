// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json.Nodes;
using FluentAssertions;
using Standard.Agents.Brokers.Times;
using Standard.Agents.Improvements;
using Standard.Agents.Improvements.Brokers.ExperimentLogs;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Improvements;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;
using Xunit;
using static Standard.Agents.Tests.Unit.Improvements.Improvements;

namespace Standard.Agents.Tests.Unit.Improvements;

// The improvement run end to end (SPEC.md §4.16), through the builder a host uses.
//
// The agent here is a stand-in that answers a case exactly when its skill says it knows it
// ("knows: total"), and the improver teaches it one case per attempt. That is enough to drive
// every rule the run owes: the baseline, acceptance only by the rule, the next improver composed
// from the accepted version, the bounds, the reserved cases kept out of the improver's sight, and
// a log row for every attempt.
public class StandardImprovementTests
{
    private const string Skill = "skills/answer.md";

    private sealed class SteppingTimeBroker : ITimeBroker
    {
        private DateTimeOffset now = new(2026, 12, 19, 0, 0, 0, TimeSpan.Zero);

        public DateTimeOffset GetCurrentDateTimeOffset() =>
            this.now = this.now.AddMinutes(1);
    }

    private readonly List<ProposalRequest> requests = [];
    private readonly InMemoryExperimentLogBroker log = new();

    private static ValueTask<CaseObservation> Agent(
        ImprovementVersion version,
        ImprovementCase improvementCase,
        CancellationToken cancellationToken)
    {
        bool knows = version.Files.TryGetValue(Skill, out string? skill)
            && skill.Contains($"knows: {improvementCase.Name}", StringComparison.Ordinal);

        return ValueTask.FromResult(Answered(knows ? $"answer: {improvementCase.Name}" : "I do not know."));
    }

    private static ImprovementCase Known(string name) => Case(name, $"answer: {name}");

    // Teaches the first case the evidence shows failing, by appending to the skill.
    private ValueTask<Proposal> Teacher(ProposalRequest request, CancellationToken cancellationToken)
    {
        this.requests.Add(request);
        string target = request.Evidence[0].CaseName;

        return ValueTask.FromResult(new Proposal(
            $"teach '{target}'",
            $"'{target}' passes",
            [target],
            $"'{target}' still fails",
            new ProposalChange(WriteFiles: new Dictionary<string, string>
            {
                [Skill] = request.Parent.Files[Skill] + $"\nknows: {target}"
            })));
    }

    private StandardImprovement Improvement(params ImprovementCase[] development) =>
        new StandardImprovement()
            .Agent(Version())
            .DevelopmentCases(development)
            .OnEvaluate(Agent)
            .UseExperimentLog(this.log)
            .UseTime(new SteppingTimeBroker());

    [Fact]
    public async Task ShouldAdvanceOneVersionForEveryAcceptedImprovementAsync()
    {
        // given
        StandardImprovement improvement = Improvement(Known("one"), Known("two"), Known("three"))
            .OnPropose(Teacher);

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        report.Versions.Select(version => version.Name).Should().Equal("V1", "V2", "V3", "V4");
        report.Versions.Skip(1).Select(version => version.Parent).Should().Equal("V1", "V2", "V3");
        report.StopReason.Should().Be(ImprovementStopReason.MaxVersionReached);
        report.Log.Should().HaveCount(3).And.OnlyContain(record => record.Decision == AttemptDecision.Accepted);
        report.Baseline!.FailedCases.Should().Equal("one", "two", "three");
        report.TimeBetweenVersions.Should().HaveCount(3);
    }

    [Fact]
    public async Task ShouldComposeTheNextImproverFromTheVersionJustAcceptedAsync()
    {
        // given
        StandardImprovement improvement = Improvement(Known("one"), Known("two"))
            .Limits(new ImprovementLimits { MaxVersion = 3 })
            .OnPropose((request, cancellationToken) =>
            {
                this.requests.Add(request);
                string target = request.Evidence[0].CaseName;

                // The first attempt also rewrites the improver's own skill: the way the next
                // version improves is part of what this one changes.
                var files = new Dictionary<string, string>
                {
                    [Skill] = request.Parent.Files[Skill] + $"\nknows: {target}"
                };

                if (request.Parent.Name == "V1")
                {
                    files["improver/improve.md"] = "Group failures by their first wrong tool call.";
                }

                return ValueTask.FromResult(new Proposal(
                    $"teach '{target}'", $"'{target}' passes", [target], $"'{target}' still fails",
                    new ProposalChange(WriteFiles: files)));
            });

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        this.requests.Should().HaveCount(2);
        this.requests[0].Improver.Name.Should().Be("V1");
        this.requests[0].Improver.Files.Should().ContainKey("improver/improve.md");
        this.requests[1].Improver.Name.Should().Be("V2");
        this.requests[1].Improver.Identity.Should().Be(report.Versions[1].Identity);
        this.requests[1].Improver.Files["improver/improve.md"].Should().Be("Group failures by their first wrong tool call.");
    }

    [Fact]
    public async Task ShouldStopAfterThreeAttemptsInARowWithoutAcceptanceAsync()
    {
        // given: a change the agent ignores is never better, so it is never accepted.
        StandardImprovement improvement = Improvement(Known("one"))
            .OnPropose((request, cancellationToken) => ValueTask.FromResult(new Proposal(
                "reword the skill", "'one' passes", ["one"], "'one' still fails",
                new ProposalChange(WriteFiles: new Dictionary<string, string>
                {
                    [Skill] = request.Parent.Files[Skill] + "\nPlease."
                }))));

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        report.StopReason.Should().Be(ImprovementStopReason.ConsecutiveWithoutAcceptance);
        report.Versions.Should().ContainSingle().Which.Name.Should().Be("V1");
        report.Log.Should().HaveCount(3).And.OnlyContain(record => record.Decision == AttemptDecision.Rejected);
        report.Log[0].Evidence.Should().StartWith("NoGain");
        report.Recommended.Name.Should().Be("V1");
    }

    [Fact]
    public async Task ShouldStopAtTheMaximumNumberOfAttemptsAsync()
    {
        // given
        int attempt = 0;

        StandardImprovement improvement = Improvement(Known("one"), Known("two"), Known("three"), Known("four"))
            .Limits(new ImprovementLimits { MaxAttempts = 4, MaxVersion = 10 })
            .OnPropose((request, cancellationToken) =>
                ++attempt % 2 == 0
                    ? this.Teacher(request, cancellationToken)
                    : ValueTask.FromResult(new Proposal(
                        "reword", "'one' passes", ["one"], "'one' still fails",
                        new ProposalChange(WriteFiles: new Dictionary<string, string>
                        {
                            [Skill] = request.Parent.Files[Skill] + $"\nPlease {attempt}."
                        }))));

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        report.StopReason.Should().Be(ImprovementStopReason.MaxAttemptsReached);
        report.Log.Select(record => record.Decision).Should().Equal(
            AttemptDecision.Rejected, AttemptDecision.Accepted, AttemptDecision.Rejected, AttemptDecision.Accepted);
        report.Versions.Select(version => version.Name).Should().Equal("V1", "V2", "V3");
    }

    [Fact]
    public async Task ShouldNeverShowTheImproverAReservedCaseAsync()
    {
        // given
        StandardImprovement improvement = Improvement(Known("one"), Known("two"))
            .ReservedCases([Known("hidden")])
            .Limits(new ImprovementLimits { MaxVersion = 3 })
            .OnPropose(Teacher);

        // when
        await improvement.RunAsync();

        // then
        this.requests.Should().NotBeEmpty();

        this.requests.Should().OnlyContain(request =>
            request.Evidence.All(evidence => evidence.CaseName != "hidden"
                && !evidence.Prompt.Contains("hidden", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ShouldRefuseToStartWhenACaseIsBothDevelopmentAndReservedAsync()
    {
        // given
        StandardImprovement improvement = Improvement(Known("one"))
            .ReservedCases([Known("one")])
            .OnPropose(Teacher);

        // when
        Func<Task> running = async () => await improvement.RunAsync();

        // then
        (await running.Should().ThrowAsync<ImprovementCoordinationValidationException>())
            .WithInnerException<InvalidImprovementCoordinationException>()
            .WithMessage("The case 'one' is both a development case and a reserved one*");
    }

    [Fact]
    public async Task ShouldStopBlockedWhenTheBaselineCannotBeEvaluatedAsync()
    {
        // given
        StandardImprovement improvement = Improvement(Known("one"))
            .OnEvaluate((version, improvementCase, cancellationToken) =>
                throw new HttpRequestException("connection refused"))
            .OnPropose(Teacher);

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        report.StopReason.Should().Be(ImprovementStopReason.Blocked);
        report.Blocker.Should().Contain("connection refused");
        report.Log.Should().BeEmpty();
        this.requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ShouldRecordARefusedAttemptThatTouchesAFrozenEntryAsync()
    {
        // given
        StandardImprovement improvement = Improvement(Known("one"))
            .Limits(new ImprovementLimits { MaxConsecutiveWithoutAcceptance = 1 })
            .OnPropose((request, cancellationToken) => ValueTask.FromResult(new Proposal(
                "raise the budget", "'one' passes", ["one"], "'one' still fails",
                new ProposalChange(SetEntries: new Dictionary<string, JsonNode?>
                {
                    ["budget"] = JsonNode.Parse("""{ "maxTokens": 999999 }""")
                }))));

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        AttemptRecord attempt = report.Log.Should().ContainSingle().Subject;
        attempt.Decision.Should().Be(AttemptDecision.Refused);
        attempt.Evidence.Should().StartWith("The 'budget' entry is frozen");
        attempt.Evaluation.Should().BeNull();
    }

    [Fact]
    public async Task ShouldRecordAnAttemptPastItsBoundAsInconclusiveAsync()
    {
        // given
        StandardImprovement improvement = Improvement(Known("one"))
            .Limits(new ImprovementLimits
            {
                AttemptTimeout = TimeSpan.FromMilliseconds(50),
                MaxConsecutiveWithoutAcceptance = 1
            })
            .OnPropose(async (request, cancellationToken) =>
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);

                throw new InvalidOperationException("unreachable");
            });

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        AttemptRecord attempt = report.Log.Should().ContainSingle().Subject;
        attempt.Decision.Should().Be(AttemptDecision.Inconclusive);
        attempt.Evidence.Should().Contain("reached its bound");
        report.Versions.Should().ContainSingle();
    }

    [Fact]
    public async Task ShouldConfirmAGainThatHoldsOnTheReservedCasesAsync()
    {
        // given: teaching 'one' also teaches the reserved 'one-again', which matches on its prefix.
        StandardImprovement improvement = Improvement(Known("one"))
            .ReservedCases([Case("one-again", "answer: one")])
            .Limits(new ImprovementLimits { MaxVersion = 2 })
            .OnEvaluate((version, improvementCase, cancellationToken) =>
                ValueTask.FromResult(Answered(
                    version.Files[Skill].Contains("knows: one", StringComparison.Ordinal)
                        ? "answer: one"
                        : "I do not know.")))
            .OnPropose(Teacher);

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        report.FinalComparison!.Confirmed.Should().BeTrue();
        report.FinalComparison.Regressions.Should().BeEmpty();
        report.Recommended.Name.Should().Be("V2");
    }

    [Fact]
    public async Task ShouldLabelAGainThatDoesNotHoldOnTheReservedCasesUnconfirmedAsync()
    {
        // given
        StandardImprovement improvement = Improvement(Known("one"))
            .ReservedCases([Known("unseen")])
            .Limits(new ImprovementLimits { MaxVersion = 2 })
            .OnPropose(Teacher);

        // when
        ImprovementReport report = await improvement.RunAsync();

        // then
        report.Versions.Should().HaveCount(2);
        report.FinalComparison!.Confirmed.Should().BeFalse();
        report.FinalComparison.Fallback.Should().Be("V1");
        report.Recommended.Name.Should().Be("V1");
    }

    [Fact]
    public async Task ShouldWriteEveryVersionAndEveryAttemptToTheWorkFolderAsync()
    {
        // given
        string folder = Path.Combine(Path.GetTempPath(), $"improvement-{Guid.NewGuid():N}");
        int attempt = 0;

        StandardImprovement improvement = new StandardImprovement()
            .Agent(Version())
            .DevelopmentCases([Known("one")])
            .OnEvaluate(Agent)
            .Limits(new ImprovementLimits { MaxVersion = 2 })
            .WorkIn(folder)
            .OnPropose((request, cancellationToken) =>
                ++attempt == 1
                    ? ValueTask.FromResult(new Proposal(
                        "touch the law", "'one' passes", ["one"], "'one' still fails",
                        new ProposalChange(WriteFiles: new Dictionary<string, string> { ["law/constitution.md"] = "x" })))
                    : this.Teacher(request, cancellationToken));

        try
        {
            // when
            ImprovementReport report = await improvement.RunAsync();

            // then
            string[] log = File.ReadAllLines(Path.Combine(folder, "RSI-LOG.md"));
            log[0].Should().StartWith("| Attempt | Parent | Change and prediction |");
            log.Skip(2).Should().HaveCount(report.Log.Count).And.HaveCount(2);
            log[2].Should().Contain("| Refused: The file 'law/constitution.md' is frozen");
            log[3].Should().Contain("Accepted as V2");

            ImprovementVersion adopted = StandardImprovement.LoadVersion(Path.Combine(folder, "versions", "V2"));
            adopted.Files[Skill].Should().EndWith("knows: one");
            File.ReadAllText(Path.Combine(folder, "RSI-REPORT.md")).Should().Contain("Accepted versions: V1 -> V2");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task ShouldTellWhetherTheSecondImproverFindsAVerifiedFixTheFirstDoesNotAsync()
    {
        // given: the first improver rewords, the second teaches; the second's own skill says so.
        ImprovementVersion parent = Version();

        ImprovementVersion wordsmith = Version("V1", files:
            [(Skill, "Answer briefly."), ("improver/improve.md", "Reword the skill.")]);

        ImprovementVersion teacher = Version("V2", files:
            [(Skill, "Answer briefly."), ("improver/improve.md", "Teach the failing case.")]);

        StandardImprovement improvement = Improvement(Known("one"))
            .OnPropose((request, cancellationToken) =>
                request.Improver.Files["improver/improve.md"] == "Teach the failing case."
                    ? this.Teacher(request, cancellationToken)
                    : ValueTask.FromResult(new Proposal(
                        "reword", "'one' passes", ["one"], "'one' still fails",
                        new ProposalChange(WriteFiles: new Dictionary<string, string> { [Skill] = "Please answer." }))));

        // when
        TrialReport trial = await improvement.TrialAsync(parent, wordsmith, teacher, [Known("one")]);

        // then
        trial.First.FoundVerifiedFix.Should().BeFalse();
        trial.Second.FoundVerifiedFix.Should().BeTrue();
        trial.SecondIsBetter.Should().BeTrue();
        this.log.Lines.Should().BeEmpty();
    }
}
