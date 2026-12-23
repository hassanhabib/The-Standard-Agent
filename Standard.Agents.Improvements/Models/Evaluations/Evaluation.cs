// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Evaluations;

/// <summary>
/// A version evaluated on a set of cases, repeatedly, under identical conditions (SPEC.md §4.16).
/// </summary>
public sealed record Evaluation(
    string Version,
    string Identity,
    IReadOnlyList<EvaluationRun> Runs)
{
    /// <summary>The cases passed in every run.</summary>
    public IReadOnlyList<string> HeldCases =>
        [.. CaseNames.Where(name => this.Runs.All(run => Passed(run, name)))];

    /// <summary>The cases failed in every run.</summary>
    public IReadOnlyList<string> FailedCases =>
        [.. CaseNames.Where(name => this.Runs.All(run => Passed(run, name) is false))];

    private IEnumerable<string> CaseNames =>
        this.Runs.SelectMany(run => run.Cases).Select(run => run.CaseName).Distinct();

    private static bool Passed(EvaluationRun run, string caseName) =>
        run.Cases.Any(caseRun => caseRun.CaseName == caseName && caseRun.Passed);
}
