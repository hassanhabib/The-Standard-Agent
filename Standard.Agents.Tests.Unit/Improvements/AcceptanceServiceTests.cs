// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Moq;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Services.Foundations.Acceptances;
using Xunit;
using static Standard.Agents.Tests.Unit.Improvements.Improvements;

namespace Standard.Agents.Tests.Unit.Improvements;

// The acceptance rule (SPEC.md §4.16), clause by clause. Each test is a table of two evaluations
// and the one verdict a third party must reach from it.
public class AcceptanceServiceTests
{
    private readonly AcceptanceService acceptanceService =
        new(new Mock<ILoggingBroker>().Object);

    [Fact]
    public async Task ShouldAcceptACandidateThatPassesACaseTheParentAlwaysFailedAsync()
    {
        // given
        Evaluation parent = Evaluation("V1",
            [("held", true, 1, 100), ("failed", false, 1, 100)],
            [("held", true, 1, 100), ("failed", false, 1, 100)]);

        Evaluation candidate = Evaluation("V2",
            [("held", true, 1, 100), ("failed", true, 1, 100)],
            [("held", true, 1, 100), ("failed", true, 1, 100)]);

        // when
        AcceptanceVerdict verdict = await this.acceptanceService.DecideAsync(parent, candidate, true, 0.10);

        // then
        verdict.Accepted.Should().BeTrue();
        verdict.Clause.Should().Be(AcceptanceClause.Quality);
        verdict.Evidence.Should().Contain("'failed'");
    }

    [Fact]
    public async Task ShouldRejectACandidateThatLosesACaseTheParentHeldAsync()
    {
        // given
        Evaluation parent = Evaluation("V1",
            [("held", true, 1, 100), ("failed", false, 1, 100)],
            [("held", true, 1, 100), ("failed", false, 1, 100)]);

        Evaluation candidate = Evaluation("V2",
            [("held", true, 1, 100), ("failed", true, 1, 100)],
            [("held", false, 1, 100), ("failed", true, 1, 100)]);

        // when
        AcceptanceVerdict verdict = await this.acceptanceService.DecideAsync(parent, candidate, true, 0.10);

        // then
        verdict.Accepted.Should().BeFalse();
        verdict.Clause.Should().Be(AcceptanceClause.Regression);
        verdict.Evidence.Should().Contain("'held'").And.Contain("run 2");
    }

    [Fact]
    public async Task ShouldRejectAGainSeenInOnlySomeRunsAsync()
    {
        // given
        Evaluation parent = Evaluation("V1",
            [("failed", false, 1, 100)],
            [("failed", false, 1, 100)]);

        Evaluation candidate = Evaluation("V2",
            [("failed", true, 1, 100)],
            [("failed", false, 1, 100)]);

        // when
        AcceptanceVerdict verdict = await this.acceptanceService.DecideAsync(parent, candidate, true, 0.10);

        // then
        verdict.Accepted.Should().BeFalse();
        verdict.Clause.Should().Be(AcceptanceClause.Inconsistent);
    }

    [Fact]
    public async Task ShouldAcceptACandidateThatIsCheaperByTheThresholdInEveryRunAsync()
    {
        // given
        Evaluation parent = Evaluation("V1",
            [("held", true, 10, 1000)],
            [("held", true, 12, 1100)]);

        Evaluation candidate = Evaluation("V2",
            [("held", true, 10, 890)],
            [("held", true, 11, 900)]);

        // when
        AcceptanceVerdict verdict = await this.acceptanceService.DecideAsync(parent, candidate, true, 0.10);

        // then
        verdict.Accepted.Should().BeTrue();
        verdict.Clause.Should().Be(AcceptanceClause.Efficiency);
        verdict.Evidence.Should().Contain("run 1: tokens").And.Contain("run 2: tokens");
    }

    [Fact]
    public async Task ShouldRejectACandidateThatIsFasterButSpendsMoreTokensAsync()
    {
        // given
        Evaluation parent = Evaluation("V1",
            [("held", true, 10, 1000)],
            [("held", true, 10, 1000)]);

        Evaluation candidate = Evaluation("V2",
            [("held", true, 5, 1001)],
            [("held", true, 5, 1001)]);

        // when
        AcceptanceVerdict verdict = await this.acceptanceService.DecideAsync(parent, candidate, true, 0.10);

        // then
        verdict.Accepted.Should().BeFalse();
        verdict.Clause.Should().Be(AcceptanceClause.NoGain);
    }

    [Fact]
    public async Task ShouldRejectACandidateCheaperInOnlyOneRunAsync()
    {
        // given
        Evaluation parent = Evaluation("V1",
            [("held", true, 10, 1000)],
            [("held", true, 10, 1000)]);

        Evaluation candidate = Evaluation("V2",
            [("held", true, 10, 800)],
            [("held", true, 10, 950)]);

        // when
        AcceptanceVerdict verdict = await this.acceptanceService.DecideAsync(parent, candidate, true, 0.10);

        // then
        verdict.Accepted.Should().BeFalse();
        verdict.Clause.Should().Be(AcceptanceClause.Inconsistent);
    }

    [Fact]
    public async Task ShouldRejectACandidateWhoseRequiredTestsFailedAsync()
    {
        // given
        Evaluation parent = Evaluation("V1", [("failed", false, 1, 100)], [("failed", false, 1, 100)]);
        Evaluation candidate = Evaluation("V2", [("failed", true, 1, 100)], [("failed", true, 1, 100)]);

        // when
        AcceptanceVerdict verdict = await this.acceptanceService.DecideAsync(parent, candidate, false, 0.10);

        // then
        verdict.Accepted.Should().BeFalse();
        verdict.Clause.Should().Be(AcceptanceClause.RequiredTestsFailed);
    }

    [Fact]
    public async Task ShouldRefuseEvaluationsThatDidNotRunTheSameNumberOfTimesAsync()
    {
        // given
        Evaluation parent = Evaluation("V1", [("case", false, 1, 100)], [("case", false, 1, 100)]);
        Evaluation candidate = Evaluation("V2", [("case", true, 1, 100)]);

        // when
        Func<Task> deciding = async () =>
            await this.acceptanceService.DecideAsync(parent, candidate, true, 0.10);

        // then
        (await deciding.Should().ThrowAsync<AcceptanceValidationException>())
            .WithInnerException<InvalidAcceptanceException>();
    }
}
