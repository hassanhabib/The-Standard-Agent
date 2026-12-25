// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Brokers.Times;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Improvements;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Orchestrations.Assessments;
using Standard.Agents.Improvements.Services.Orchestrations.Candidates;
using Standard.Agents.Improvements.Services.Orchestrations.Histories;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Coordinations.Improvements;

// The improvement run (SPEC.md §4.16): a baseline, then attempts from the active version until a
// bound stops it, then V1 and the last accepted version on the reserved cases. Each accepted
// version is the next attempt's improver, so the way it improves is improved too. It deploys
// nothing: it returns versions and a report, and adopting one is the host's act.
public partial class ImprovementCoordinationService : IImprovementCoordinationService
{
    private readonly ICandidateOrchestrationService candidateOrchestrationService;
    private readonly IAssessmentOrchestrationService assessmentOrchestrationService;
    private readonly IHistoryOrchestrationService historyOrchestrationService;
    private readonly ITimeBroker timeBroker;
    private readonly ILoggingBroker loggingBroker;

    public ImprovementCoordinationService(
        ICandidateOrchestrationService candidateOrchestrationService,
        IAssessmentOrchestrationService assessmentOrchestrationService,
        IHistoryOrchestrationService historyOrchestrationService,
        ITimeBroker timeBroker,
        ILoggingBroker loggingBroker)
    {
        this.candidateOrchestrationService = candidateOrchestrationService;
        this.assessmentOrchestrationService = assessmentOrchestrationService;
        this.historyOrchestrationService = historyOrchestrationService;
        this.timeBroker = timeBroker;
        this.loggingBroker = loggingBroker;
    }

    public ValueTask<ImprovementReport> ImproveAsync(
        ImprovementRun run,
        CancellationToken cancellationToken) =>
        TryCatch(async () =>
        {
            ValidateRun(run);
            DateTimeOffset startedAt = this.timeBroker.GetCurrentDateTimeOffset();

            ImprovementVersion first = await this.historyOrchestrationService.ActivateVersionAsync(
                run.First with { Name = "V1", Parent = null });

            Evaluation baseline;

            try
            {
                baseline = await this.assessmentOrchestrationService.EvaluateVersionAsync(
                    first, run.DevelopmentCases, run.Limits.Repetitions, cancellationToken);
            }
            catch (Xeption exception) when (exception is AssessmentOrchestrationDependencyValidationException
                or AssessmentOrchestrationDependencyException
                or AssessmentOrchestrationServiceException)
            {
                // No baseline, nothing to be better than: stop and say why.
                return new ImprovementReport(
                    [first], [], Baseline: null, FinalComparison: null, [],
                    ImprovementStopReason.Blocked,
                    Blocker: $"The baseline could not be evaluated: {Innermost(exception)}");
            }

            List<ImprovementVersion> versions = [first];
            List<Evaluation> evaluations = [baseline];
            List<AttemptRecord> log = [];
            List<DateTimeOffset> acceptedAt = [startedAt];
            int consecutiveWithoutAcceptance = 0;
            ImprovementStopReason stopReason;

            while (true)
            {
                if (versions.Count >= run.Limits.MaxVersion)
                {
                    stopReason = ImprovementStopReason.MaxVersionReached;

                    break;
                }

                if (log.Count >= run.Limits.MaxAttempts)
                {
                    stopReason = ImprovementStopReason.MaxAttemptsReached;

                    break;
                }

                if (consecutiveWithoutAcceptance >= run.Limits.MaxConsecutiveWithoutAcceptance)
                {
                    stopReason = ImprovementStopReason.ConsecutiveWithoutAcceptance;

                    break;
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    stopReason = ImprovementStopReason.Cancelled;

                    break;
                }

                ImprovementVersion active = versions[^1];

                AttemptOutcome outcome = await AttemptAsync(
                    number: log.Count + 1,
                    parent: active,
                    parentEvaluation: evaluations[^1],
                    improver: active,
                    log,
                    candidateName: $"V{versions.Count + 1}",
                    run.DevelopmentCases,
                    run.Limits,
                    run.Rounds is { Count: > 0 } rounds
                        ? rounds[Math.Min(log.Count, rounds.Count - 1)]
                        : run.MutableEntries,
                    cancellationToken);

                log.Add(await this.historyOrchestrationService.RecordAttemptAsync(outcome.Record));
                run.OnAttempt?.Invoke(outcome.Record);

                if (outcome.Record.Decision == AttemptDecision.Accepted)
                {
                    versions.Add(
                        await this.historyOrchestrationService.ActivateVersionAsync(outcome.Candidate!));

                    evaluations.Add(outcome.Evaluation!);
                    acceptedAt.Add(this.timeBroker.GetCurrentDateTimeOffset());
                    consecutiveWithoutAcceptance = 0;
                }
                else
                {
                    consecutiveWithoutAcceptance++;
                }
            }

            FinalComparison? comparison =
                stopReason is ImprovementStopReason.Cancelled || versions.Count < 2 || run.ReservedCases.Count == 0
                    ? null
                    : await CompareAsync(versions[0], versions[^1], run, cancellationToken);

            TimeSpan[] between =
                [.. acceptedAt.Zip(acceptedAt.Skip(1), (earlier, later) => later - earlier)];

            return new ImprovementReport(versions, log, baseline, comparison, between, stopReason);
        });

    public ValueTask<TrialReport> TrialAsync(
        TrialRequest request,
        CancellationToken cancellationToken) =>
        TryCatch(async () =>
        {
            ValidateTrial(request);

            Evaluation parentEvaluation = await this.assessmentOrchestrationService.EvaluateVersionAsync(
                request.Parent, request.Cases, request.Limits.Repetitions, cancellationToken);

            // Each improver works on its own copy of the same parent, with the same evidence, the
            // same bound and the same tools. Nothing here is recorded or activated: a trial is
            // evidence about the improvers, never a step in the history.
            TrialResult first = await TrialOneAsync(request.FirstImprover);
            TrialResult second = await TrialOneAsync(request.SecondImprover);

            return new TrialReport(first, second);

            async ValueTask<TrialResult> TrialOneAsync(ImprovementVersion improver)
            {
                AttemptOutcome outcome = await AttemptAsync(
                    number: 1,
                    parent: request.Parent,
                    parentEvaluation,
                    improver,
                    log: [],
                    candidateName: $"{request.Parent.Name}-trial-{improver.Name}",
                    request.Cases,
                    request.Limits,
                    request.MutableEntries,
                    cancellationToken);

                int evaluationTokens = outcome.Evaluation?.Runs.Sum(run => run.Tokens) ?? 0;

                return new TrialResult(
                    improver.Name,
                    outcome.Record.Decision,
                    outcome.Record.Evidence,
                    outcome.Record.Elapsed,
                    outcome.Record.ProposalTokens + evaluationTokens);
            }
        });

    // One attempt: propose, derive, test, evaluate, decide, under its time bound. Never throws for
    // what an attempt can end in: a refusal, a rejection, an unreachable improver and a bound reached
    // are all records. Only the caller's own cancellation leaves it.
    private async ValueTask<AttemptOutcome> AttemptAsync(
        int number,
        ImprovementVersion parent,
        Evaluation parentEvaluation,
        ImprovementVersion improver,
        IReadOnlyList<AttemptRecord> log,
        string candidateName,
        IReadOnlyList<ImprovementCase> cases,
        ImprovementLimits limits,
        IReadOnlyList<string> mutableEntries,
        CancellationToken cancellationToken)
    {
        DateTimeOffset startedAt = this.timeBroker.GetCurrentDateTimeOffset();
        using var bound = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bound.CancelAfter(limits.AttemptTimeout);

        var request = new ProposalRequest(
            parent, improver, log, Evidence(parentEvaluation, cases), mutableEntries);

        Candidate? candidate = null;

        AttemptOutcome Ended(AttemptDecision decision, string evidence, Evaluation? evaluation = null) =>
            new(
                new AttemptRecord(
                    number,
                    parent.Name,
                    candidate?.Proposal.Description ?? "(no proposal)",
                    candidate?.Proposal.Prediction ?? "-",
                    decision,
                    evidence,
                    evaluation,
                    decision == AttemptDecision.Accepted ? candidateName : null,
                    startedAt,
                    this.timeBroker.GetCurrentDateTimeOffset() - startedAt,
                    candidate?.Proposal.Tokens ?? 0),
                decision == AttemptDecision.Accepted ? candidate!.Version : null,
                evaluation);

        try
        {
            candidate = await this.candidateOrchestrationService.ProposeCandidateAsync(
                request, candidateName, bound.Token);

            if (candidate.Version is null)
            {
                return Ended(AttemptDecision.Refused, candidate.Refusal ?? "derivation refused the change");
            }

            Assessment assessment = await this.assessmentOrchestrationService.AssessCandidateAsync(
                parentEvaluation,
                candidate.Version,
                cases,
                limits.Repetitions,
                limits.EfficiencyThreshold,
                bound.Token);

            return Ended(
                assessment.Verdict.Accepted ? AttemptDecision.Accepted : AttemptDecision.Rejected,
                $"{assessment.Verdict.Clause}: {assessment.Verdict.Evidence}",
                assessment.Evaluation);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
            return Ended(
                AttemptDecision.Inconclusive,
                $"the attempt reached its bound of {limits.AttemptTimeout.TotalMinutes:0.#} minutes; the parent stays");
        }
        catch (Xeption exception) when (exception
            is CandidateOrchestrationDependencyValidationException
            or AssessmentOrchestrationDependencyValidationException)
        {
            return Ended(AttemptDecision.Refused, Innermost(exception));
        }
        catch (Xeption exception) when (exception
            is CandidateOrchestrationDependencyException
            or CandidateOrchestrationServiceException
            or AssessmentOrchestrationDependencyException
            or AssessmentOrchestrationServiceException)
        {
            return Ended(AttemptDecision.Inconclusive, $"the attempt could not finish: {Innermost(exception)}");
        }
    }

    private async ValueTask<FinalComparison> CompareAsync(
        ImprovementVersion first,
        ImprovementVersion last,
        ImprovementRun run,
        CancellationToken cancellationToken)
    {
        Evaluation firstOnReserved = await this.assessmentOrchestrationService.EvaluateVersionAsync(
            first, run.ReservedCases, run.Limits.Repetitions, cancellationToken);

        Evaluation lastOnReserved = await this.assessmentOrchestrationService.EvaluateVersionAsync(
            last, run.ReservedCases, run.Limits.Repetitions, cancellationToken);

        string[] regressions =
            [.. firstOnReserved.HeldCases.Where(name => lastOnReserved.HeldCases.Contains(name) is false)];

        bool confirmed = regressions.Length == 0
            && lastOnReserved.HeldCases.Count > firstOnReserved.HeldCases.Count;

        return new FinalComparison(
            firstOnReserved,
            lastOnReserved,
            regressions,
            confirmed,
            Fallback: confirmed ? last.Name : first.Name);
    }

    // What the improver sees: every development case the parent did not hold, from the first run
    // it failed in. Built only from the development cases, so a reserved case cannot reach it.
    private static IReadOnlyList<CaseEvidence> Evidence(
        Evaluation parentEvaluation,
        IReadOnlyList<ImprovementCase> cases)
    {
        List<CaseEvidence> evidence = [];

        foreach (ImprovementCase improvementCase in cases)
        {
            CaseRun? failure = parentEvaluation.Runs
                .SelectMany(run => run.Cases)
                .FirstOrDefault(caseRun => caseRun.CaseName == improvementCase.Name && caseRun.Passed is false);

            if (failure is null)
            {
                continue;
            }

            evidence.Add(new CaseEvidence(
                improvementCase.Name,
                improvementCase.Prompt,
                failure.Observation.Answer,
                failure.Observation.Status,
                failure.Observation.ToolCalls,
                failure.Observation.FailedCalls,
                improvementCase.AnswerMustContain ?? [],
                improvementCase.AnswerMustNotContain ?? [],
                improvementCase.ExpectedTools));
        }

        return evidence;
    }

    private static string Innermost(Exception exception)
    {
        Exception innermost = exception;

        while (innermost.InnerException is not null)
        {
            innermost = innermost.InnerException;
        }

        return innermost.Message;
    }

    private sealed record AttemptOutcome(
        AttemptRecord Record,
        ImprovementVersion? Candidate,
        Evaluation? Evaluation);
}
