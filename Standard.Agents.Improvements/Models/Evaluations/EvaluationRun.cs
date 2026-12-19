// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Evaluations;

/// <summary>One pass over every development case.</summary>
public sealed record EvaluationRun(IReadOnlyList<CaseRun> Cases)
{
    public int PassedCount => this.Cases.Count(run => run.Passed);

    public TimeSpan Elapsed =>
        this.Cases.Aggregate(TimeSpan.Zero, (total, run) => total + run.Observation.Elapsed);

    public int Tokens => this.Cases.Sum(run => run.Observation.Tokens);

    public int ToolCalls => this.Cases.Sum(run => run.Observation.ToolCalls.Count);

    public int FailedCalls => this.Cases.Sum(run => run.Observation.FailedCalls);
}
