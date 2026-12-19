// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Globalization;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Evaluations;

namespace Standard.Agents.Improvements.Services.Foundations.Acceptances;

// The acceptance rule (SPEC.md §4.16), and nothing else decides. Deterministic: a third party given
// the same two evaluations reaches the same verdict. Like ReturnService, it wraps no broker: it
// reaches no resource, it only rules.
public partial class AcceptanceService : IAcceptanceService
{
    private readonly ILoggingBroker loggingBroker;

    public AcceptanceService(ILoggingBroker loggingBroker) =>
        this.loggingBroker = loggingBroker;

    public ValueTask<AcceptanceVerdict> DecideAsync(
        Evaluation parent,
        Evaluation candidate,
        bool requiredTestsPassed,
        double efficiencyThreshold) =>
        TryCatch(async () =>
        {
            ValidateDecision(parent, candidate, efficiencyThreshold);

            return Decide(parent, candidate, requiredTestsPassed, efficiencyThreshold);
        });

    private static AcceptanceVerdict Decide(
        Evaluation parent,
        Evaluation candidate,
        bool requiredTestsPassed,
        double threshold)
    {
        if (requiredTestsPassed is false)
        {
            return Rejected(AcceptanceClause.RequiredTestsFailed, "a required test failed");
        }

        for (int run = 0; run < candidate.Runs.Count; run++)
        {
            string? lost = parent.HeldCases.FirstOrDefault(name => Passed(candidate.Runs[run], name) is false);

            if (lost is not null)
            {
                return Rejected(
                    AcceptanceClause.Regression,
                    $"'{lost}', which the parent passed in every run, failed in run {run + 1}");
            }
        }

        string[] gained =
            [.. parent.FailedCases.Where(name => candidate.Runs.All(run => Passed(run, name)))];

        if (gained.Length > 0)
        {
            return new AcceptanceVerdict(
                Accepted: true,
                AcceptanceClause.Quality,
                $"{Quoted(gained)} failed in every parent run and passed in every candidate run");
        }

        string[] efficiencies =
            [.. Enumerable.Range(0, candidate.Runs.Count)
                .Select(run => Efficiency(parent.Runs[run], candidate.Runs[run], threshold))
                .OfType<string>()];

        if (efficiencies.Length == candidate.Runs.Count)
        {
            return new AcceptanceVerdict(
                Accepted: true,
                AcceptanceClause.Efficiency,
                string.Join("; ", efficiencies.Select((saving, run) => $"run {run + 1}: {saving}")));
        }

        string[] partial =
            [.. parent.FailedCases.Where(name => candidate.Runs.Any(run => Passed(run, name)))];

        if (partial.Length > 0)
        {
            return Rejected(
                AcceptanceClause.Inconsistent,
                $"{Quoted(partial)} passed in some candidate runs and not in others");
        }

        if (efficiencies.Length > 0)
        {
            return Rejected(
                AcceptanceClause.Inconsistent,
                $"cheaper in {efficiencies.Length} of {candidate.Runs.Count} runs, not in every run");
        }

        return Rejected(AcceptanceClause.NoGain, "no case gained and no run was cheaper by the threshold");
    }

    // Cheaper by the threshold in time or tokens, without passing fewer cases or costing more in
    // the other measure. Null when this run does not qualify.
    private static string? Efficiency(EvaluationRun parent, EvaluationRun candidate, double threshold)
    {
        if (candidate.PassedCount < parent.PassedCount)
        {
            return null;
        }

        double parentSeconds = parent.Elapsed.TotalSeconds;
        double candidateSeconds = candidate.Elapsed.TotalSeconds;

        bool faster = parentSeconds > 0
            && candidateSeconds <= (1 - threshold) * parentSeconds
            && candidate.Tokens <= parent.Tokens;

        bool leaner = parent.Tokens > 0
            && candidate.Tokens <= (1 - threshold) * parent.Tokens
            && candidateSeconds <= parentSeconds;

        if (faster)
        {
            return $"time {Saving(parentSeconds, candidateSeconds)} lower";
        }

        if (leaner)
        {
            return $"tokens {Saving(parent.Tokens, candidate.Tokens)} lower";
        }

        return null;
    }

    private static string Saving(double parent, double candidate) =>
        ((parent - candidate) / parent).ToString("P0", CultureInfo.InvariantCulture);

    private static bool Passed(EvaluationRun run, string caseName) =>
        run.Cases.Any(caseRun => caseRun.CaseName == caseName && caseRun.Passed);

    private static string Quoted(IEnumerable<string> names) =>
        string.Join(", ", names.Select(name => $"'{name}'"));

    private static AcceptanceVerdict Rejected(AcceptanceClause clause, string evidence) =>
        new(Accepted: false, clause, evidence);
}
